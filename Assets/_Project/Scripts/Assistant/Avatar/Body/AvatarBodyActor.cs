using System.Collections;
using System.Collections.Generic;
using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Scenarios;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace HorizonVR
{
    /// <summary>
    /// Presentation layer for the avatar's body: after Unity has validated and executed an assistant action, the
    /// avatar walks there (NavMeshAgent + Rocketbox walk clip), faces it, crouches for low targets, reaches with
    /// humanoid IK and carries the object in its hand to where the logic already put it. The world model is never
    /// changed here; remove this component and actions still happen instantly.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class AvatarBodyActor : MonoBehaviour, IAvatarBody
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int WalkMulId = Animator.StringToHash("WalkMul");
        static readonly int CrouchId = Animator.StringToHash("Crouch");
        static readonly int CrouchDownId = Animator.StringToHash("CrouchDown");

        [SerializeField] bool animateAssistantActions = true;
        [SerializeField, Tooltip("Natural speed of the walk clip (m/s)")] float clipWalkSpeed = 1.1f;
        [SerializeField] float reachSeconds = 0.5f;
        [SerializeField] float crouchSeconds = 0.9f;
        [SerializeField] float walkTimeout = 10f;
        [SerializeField, Range(0f, 1f), Tooltip("How far the arm extends when pointing at an object")] float pointWeight = 0.9f;

        sealed class Job
        {
            public ActionVerb Verb;
            public string Id;
            public Transform Obj;
            public bool Carry;
            public ObjectPoseTracker.Placement To;
            public Vector3 Target;
            public Vector3? Drop;
            public bool Cancelled;
        }

        readonly Queue<Job> _jobs = new Queue<Job>();
        Animator _anim;
        NavMeshAgent _agent;
        ScenarioRuntime _runtime;
        SceneRegistry _registry;
        WorldModel _world;
        ObjectPoseTracker _poses;
        Job _current;
        Coroutine _loop;
        Vector3 _reachPoint;
        float _reachWeight;

        public bool IsBusy => _current != null || _jobs.Count > 0;
        public Vector3? LookPoint { get; private set; }
        public string CarryingId { get; private set; }
        public int CompletedJobs { get; private set; }
        public bool CanWalk => _agent != null && _agent.enabled && _agent.isOnNavMesh;

        void Awake()
        {
            _anim = GetComponent<Animator>();
            _agent = GetComponent<NavMeshAgent>();
            if (_agent == null) return;
            _agent.updateRotation = false;
            // The agent ships disabled (AvatarBodySetup): enabling it before the scenario's NavMeshSurface has added its
            // data logs "Failed to create agent because there is no valid NavMesh" and leaves it off the mesh. Scene
            // activation order differs between the editor and players, so it is only enabled once the mesh is there.
            _agent.enabled = false;
        }

        void OnEnable()
        {
            ScenarioRuntime.ActiveChanged += Bind;
            Bind(ScenarioRuntime.Active != null ? ScenarioRuntime.Active : FindAnyObjectByType<ScenarioRuntime>());
        }

        void OnDisable()
        {
            ScenarioRuntime.ActiveChanged -= Bind;
            Bind(null);
        }

        [SerializeField, Tooltip("Give up waiting for a NavMesh after this long (then act from where it stands)")]
        float navMeshWaitSeconds = 5f;

        void Start()
        {
            PlayerNavObstacle.Ensure(); // never walk through the user
            if (_agent != null && !TryPlaceOnNavMesh()) StartCoroutine(WaitForNavMesh());
        }

        /// <summary>Enables the agent and warps it onto the NavMesh under the avatar; false if there is none yet.</summary>
        bool TryPlaceOnNavMesh()
        {
            if (!NavMesh.SamplePosition(transform.position, out var hit, 1.5f, NavMesh.AllAreas)) return false;
            // The baked mesh floats a few cm above the floor; offset so the feet stay on the real floor.
            if (Physics.Raycast(hit.position + Vector3.up * 0.3f, Vector3.down, out var floor, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                _agent.baseOffset = Mathf.Clamp(floor.point.y - hit.position.y, -0.2f, 0.2f);
            _agent.enabled = true;
            _agent.Warp(hit.position);
            if (!_agent.isOnNavMesh) { _agent.enabled = false; return false; }
            _agent.isStopped = true;
            Debug.Log($"[HorizonVR] {name}: on the NavMesh, can walk.");
            return true;
        }

        IEnumerator WaitForNavMesh()
        {
            var until = Time.time + navMeshWaitSeconds;
            var rebuilt = false;
            while (Time.time < until)
            {
                yield return null;
                if (TryPlaceOnNavMesh()) yield break;
                if (!rebuilt) rebuilt = EnsureSceneNavMesh();
            }

            Debug.LogWarning($"[HorizonVR] {name}: no NavMesh within {navMeshWaitSeconds:0} s; assistant actions play without walking.");
        }

        /// <summary>
        /// The scenario's NavMeshSurface should carry baked data (HorizonVR > Scenarios > Bake NavMesh). If it has none
        /// (unbaked new level) bake it now from colliders — render meshes aren't readable in player builds.
        /// </summary>
        bool EnsureSceneNavMesh()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var surface in root.GetComponentsInChildren<NavMeshSurface>())
            {
                if (!surface.isActiveAndEnabled) continue;
                if (surface.navMeshData == null)
                {
                    Debug.LogWarning($"[HorizonVR] {gameObject.scene.name}: NavMeshSurface has no baked data; baking at runtime from colliders.");
                    surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                    surface.BuildNavMesh();
                }
                else surface.AddData(); // no-op when already added
            }

            return true;
        }

        void Bind(ScenarioRuntime runtime)
        {
            if (_runtime == runtime) return;
            if (_runtime != null)
            {
                _runtime.OutcomeProcessed -= OnOutcome;
                if (_registry != null) _registry.Rebuilt -= OnRebuilt;
            }

            OnRebuilt(null);
            _runtime = runtime;
            _registry = runtime != null ? runtime.GetComponent<SceneRegistry>() : null;
            if (_runtime == null) return;
            _runtime.OutcomeProcessed += OnOutcome;
            if (_registry == null) return;
            _registry.Rebuilt += OnRebuilt;
            if (_registry.World != null && _runtime.IsInitialised) OnRebuilt(_registry.World);
        }

        void OnRebuilt(WorldModel world)
        {
            if (_world != null) _world.Changed -= OnWorldChanged;
            _world = world;
            _poses = world != null ? new ObjectPoseTracker(_registry) : null;
            if (_world != null) _world.Changed += OnWorldChanged; // after the registry's own handler: poses are final
        }

        void OnWorldChanged(WorldChange change)
        {
            if (change.Kind == WorldChangeKind.ObjectMoved)
            {
                _poses?.OnMoved(change.ObjectId);
                Cancel(change.ObjectId, keepTransform: true); // moved again: the registry already placed it
            }
            else if (change.Kind == WorldChangeKind.FlagSet && change.Key == ObjectFlags.Held &&
                     _current != null && _current.Carry && _current.Id == change.ObjectId)
                Cancel(change.ObjectId, keepTransform: false); // the user grabbed it mid-carry
        }

        void OnOutcome(ActionOutcomeRecord outcome)
        {
            var request = outcome.Request;
            if (request.Source != ActionSource.Assistant) _poses?.TakeMove(request.TargetId, out _, out _); // nothing to show
            if (!animateAssistantActions || !outcome.Accepted || request.Source != ActionSource.Assistant || _poses == null) return;
            if (!_poses.TryGetTransform(request.TargetId, out var obj)) return;

            var job = new Job { Verb = request.Verb, Id = request.TargetId, Obj = obj };
            if (request.Verb == ActionVerb.Move && _poses.TakeMove(request.TargetId, out var from, out var to))
            {
                job.Carry = true;
                job.To = to;
                job.Drop = Center(obj);                      // still at the final pose here
                obj.SetPositionAndRotation(from.position, from.rotation); // show it where it was; deliver it later
                job.Target = Center(obj);
            }
            else job.Target = Center(obj);

            _jobs.Enqueue(job);
            if (_loop == null) _loop = StartCoroutine(RunJobs());
        }

        IEnumerator RunJobs()
        {
            while (_jobs.Count > 0)
            {
                _current = _jobs.Dequeue();
                if (!_current.Cancelled && _current.Obj != null) yield return Run(_current);
                Finish(_current);
                if (!_current.Cancelled && _current.Obj != null)
                    GetComponent<IAvatarBodyListener>()?.OnBodyActionDone(_current.Verb, _current.Obj);
                _current = null;
                CompletedJobs++;
            }

            _loop = null;
        }

        IEnumerator Run(Job job)
        {
            var steps = BodyActionPlanner.Plan(job.Verb, transform.position, job.Target, job.Drop);
            for (var i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                if (job.Cancelled) yield break;
                LookPoint = step.Position;
                switch (step.Kind)
                {
                    case BodyStepKind.WalkTo: // the planner always follows WalkTo with Face(target)
                        var reachFor = i + 1 < steps.Count ? steps[i + 1].Position : step.Position;
                        yield return Walk(step.Position, reachFor, job);
                        break;
                    case BodyStepKind.Face: yield return Face(step.Position); break;
                    case BodyStepKind.Crouch:
                        _anim.SetBool(CrouchId, true);
                        _anim.SetTrigger(CrouchDownId);
                        yield return new WaitForSeconds(crouchSeconds);
                        break;
                    case BodyStepKind.Stand:
                        _anim.SetBool(CrouchId, false);
                        yield return new WaitForSeconds(crouchSeconds * 0.8f);
                        break;
                    case BodyStepKind.Reach: yield return Reach(step.Position, 1f); break;
                    case BodyStepKind.Grab:
                        AttachToHand(job.Obj);
                        CarryingId = job.Id;
                        yield return Reach(step.Position, 0f);
                        break;
                    case BodyStepKind.Release:
                        job.To.ApplyTo(job.Obj);
                        CarryingId = null;
                        job.Carry = false;
                        yield return Reach(step.Position, 0f);
                        break;
                    case BodyStepKind.Demonstrate:
                        GetComponent<IAvatarGestures>()?.PlayGesture(AvatarGesture.Demonstrate, job.Obj);
                        yield return new WaitForSeconds(1.5f);
                        break;
                    case BodyStepKind.Point: // straight arm toward the object (humanoid IK), hold, relax
                        var aim = PointAim(step.Position);
                        yield return Reach(aim, pointWeight);
                        yield return new WaitForSeconds(0.5f);
                        yield return Reach(aim, 0f);
                        break;
                }
            }
        }

        IEnumerator Walk(Vector3 spot, Vector3 reachFor, Job job)
        {
            if (!CanWalk) yield break; // no NavMesh: act from where it stands
            spot = WalkableSpot.Find(spot, reachFor);
            _agent.isStopped = false;
            _agent.SetDestination(spot);
            var end = Time.time + walkTimeout;
            while (!job.Cancelled && Time.time < end &&
                   (_agent.pathPending || _agent.remainingDistance > _agent.stoppingDistance + 0.05f))
            {
                var v = _agent.velocity;
                v.y = 0f;
                _anim.SetFloat(SpeedId, v.magnitude, 0.1f, Time.deltaTime); // Animator damping: smooth start/stop
                _anim.SetFloat(WalkMulId, Mathf.Clamp(v.magnitude / clipWalkSpeed, 0.6f, 1.4f), 0.2f, Time.deltaTime);
                if (v.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v), Time.deltaTime * 8f);
                yield return null;
            }

            _agent.isStopped = true;
            _agent.velocity = Vector3.zero;
            _anim.SetFloat(SpeedId, 0f);
        }

        IEnumerator Face(Vector3 point)
        {
            var dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) yield break;
            var from = transform.rotation;
            var to = Quaternion.LookRotation(dir);
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            transform.rotation = to;
        }

        IEnumerator Reach(Vector3 point, float targetWeight)
        {
            _reachPoint = point;
            var start = _reachWeight;
            for (var t = 0f; t < 1f; t += Time.deltaTime / reachSeconds)
            {
                _reachWeight = Mathf.Lerp(start, targetWeight, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            _reachWeight = targetWeight;
        }

        /// <summary>Where the right hand goes to point at <paramref name="target"/>: an arm's length from the shoulder.</summary>
        Vector3 PointAim(Vector3 target)
        {
            var shoulder = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            return shoulder != null ? shoulder.position + (target - shoulder.position).normalized * 0.55f : target;
        }

        void AttachToHand(Transform obj)
        {
            var hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) return;
            var finger = _anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var palm = finger != null ? (hand.position + finger.position) * 0.5f : hand.position;
            obj.SetParent(hand, true);
            obj.position += palm - Center(obj);
        }

        void Cancel(string id, bool keepTransform)
        {
            foreach (var job in _jobs)
                if (job.Id == id) { job.Cancelled = true; if (keepTransform) job.Carry = false; }
            if (_current == null || _current.Id != id) return;
            _current.Cancelled = true;
            if (keepTransform) _current.Carry = false;
        }

        /// <summary>Whatever happened, the object ends exactly where the logic put it and the body relaxes.</summary>
        void Finish(Job job)
        {
            if (job.Carry && job.Obj != null) job.To.ApplyTo(job.Obj);
            CarryingId = null;
            LookPoint = null;
            _reachWeight = 0f;
            _anim.SetBool(CrouchId, false);
            _anim.SetFloat(SpeedId, 0f);
            if (_agent != null && _agent.isOnNavMesh) _agent.isStopped = true;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (_reachWeight <= 0f) return;
            _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, _reachWeight);
            _anim.SetIKPosition(AvatarIKGoal.RightHand, _reachPoint);
        }

        static Vector3 Center(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }
    }
}
