using HorizonVR.Actions;
using HorizonVR.Assistant;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>Persona data vs avatar behaviour: one base class, data-driven looks and voices, thin subclasses.</summary>
    public class PersonaTests
    {
        const string Dir = "Assets/_Project/ScriptableObjects/Personas/";

        static AssistantPersona Load(string name)
        {
            var persona = AssetDatabase.LoadAssetAtPath<AssistantPersona>(Dir + name + ".asset");
            Assert.IsNotNull(persona, name + " persona asset (HorizonVR > Avatar > Create Default Personas)");
            return persona;
        }

        [Test]
        public void ChefAndAssemblyHelper_AreDifferentPeople()
        {
            var chef = Load("Chef");
            var helper = Load("AssemblyHelper");
            Assert.AreEqual("chef", chef.key);
            Assert.AreEqual("pc_technician", helper.key);
            Assert.AreNotEqual(chef.voice, helper.voice);
            Assert.AreNotEqual(chef.model, helper.model, "different Rocketbox character");
            Assert.AreNotEqual(chef.animationSet, helper.animationSet);
            Assert.AreNotEqual(chef.accentColor, helper.accentColor);
            Assert.AreNotEqual(chef.displayName, helper.displayName);
        }

        [TestCase("Chef", typeof(ChefAvatar))]
        [TestCase("AssemblyHelper", typeof(AssemblyHelperAvatar))]
        public void Prefab_HasTheRightSubclassAndPersona(string name, System.Type type)
        {
            var persona = Load(name);
            Assert.IsNotNull(persona.prefab, "built by HorizonVR > Avatar > Build Avatar Prefabs");
            var avatar = persona.prefab.GetComponent<AssistantAvatar>();
            Assert.IsInstanceOf(type, avatar);
            Assert.AreSame(persona, avatar.Persona);
            Assert.IsNotNull(persona.prefab.GetComponent<AvatarBodyActor>(), "shared body layer");
            Assert.IsNotNull(persona.prefab.GetComponentInChildren<AvatarNameTag>(true), "shared name tag");
            Assert.IsTrue(persona.prefab.GetComponent<Animator>().avatar.isHuman);
            Assert.IsNotNull(persona.prefab.GetComponent<Animator>().runtimeAnimatorController);
        }

        [Test]
        public void GestureOverrides_ReplaceTheRequestedGesture()
        {
            var persona = ScriptableObject.CreateInstance<AssistantPersona>();
            persona.gestureOverrides.Add(new AssistantPersona.GestureOverride { when = AvatarGesture.Point, play = AvatarGesture.Nod });
            Assert.AreEqual(AvatarGesture.Nod, persona.Resolve(AvatarGesture.Point));
            Assert.AreEqual(AvatarGesture.Demonstrate, persona.Resolve(AvatarGesture.Demonstrate));
            Object.DestroyImmediate(persona);
        }

        [Test]
        public void Subclasses_OnlyChangeManner()
        {
            var go = new GameObject("t");
            try
            {
                AssistantAvatar chef = go.AddComponent<ChefAvatar>();
                Assert.AreEqual(AvatarGesture.Demonstrate, chef.GestureFor(ActionVerb.Use));
                Object.DestroyImmediate(chef);
                AssistantAvatar helper = go.AddComponent<AssemblyHelperAvatar>();
                Assert.AreEqual(AvatarGesture.Nod, helper.GestureFor(ActionVerb.Confirm));
                Assert.AreEqual(AvatarGesture.Point, helper.GestureFor(ActionVerb.Select));
                Object.DestroyImmediate(helper);
                AssistantAvatar standard = go.AddComponent<StandardAssistantAvatar>();
                Assert.AreEqual(AvatarGesture.Point, standard.GestureFor(ActionVerb.Use));
                Assert.IsNull(standard.PersonaKey, "no persona: backend falls back to the scenario default");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
