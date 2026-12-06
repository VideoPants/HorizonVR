# HorizonVR

A VR training app for Meta Quest. An on-screen assistant walks you through a Kitchen cooking task and a PC Assembly task.

![Kitchen](Screenshots/kitchen_wide.png)

![The chef assistant at the kitchen table](Screenshots/kitchen_chef.png)

![PC Assembly room](Screenshots/pc_wide.png)

![The PC technician assistant at the workbench](Screenshots/pc_helper.png)

## How it fits together

The language model proposes actions. Unity checks them and then carries them out.

```mermaid
flowchart LR
  subgraph client["Unity client"]
    quest["Meta Quest"]
    editor["Unity Editor"]
  end
  subgraph api["FastAPI backend"]
    health["health"]
    assistant["assistant"]
    llmmod["llm"]
    speech["speech"]
    telemetry["telemetry"]
    evaluation["evaluation"]
  end
  providers["LLM providers"]
  whisper["Whisper STT"]
  kokoro["Kokoro TTS"]
  db[("Postgres or SQLite")]

  quest --> assistant
  editor --> assistant
  quest --> speech
  editor --> speech
  assistant --> llmmod
  llmmod --> providers
  speech --> whisper
  speech --> kokoro
  assistant --> telemetry
  telemetry --> db
  evaluation --> db
```

A typical turn, from speech or pointing through to the avatar acting and speaking:

```mermaid
sequenceDiagram
  actor User
  participant Unity as Unity client
  participant Speech as speech module
  participant Assistant as assistant module
  participant Agent as LangGraph agent

  User->>Unity: Speaks or points at an object
  Unity->>Unity: Build scene state and pointed object id
  Unity->>Speech: POST /v1/speech/transcribe
  Speech->>Speech: Whisper speech-to-text
  Speech-->>Unity: Transcript
  Unity->>Assistant: POST /v1/assistant/propose
  Assistant->>Agent: context, agent, and tools
  Agent-->>Assistant: Proposed actions and spoken reply
  Assistant-->>Unity: AssistantReply
  Unity->>Unity: Validate and execute actions
  Unity->>Unity: Avatar performs the actions
  Unity->>Speech: POST /v1/speech/synthesize
  Speech->>Speech: Kokoro text-to-speech
  Speech-->>Unity: Spoken audio
  Unity->>User: Avatar speaks
```

## Repo layout

```
.
├── Assets/
│   ├── _Project/                          # Unity content for the app
│   │   ├── Art/
│   │   │   ├── Characters/                # avatar models
│   │   │   ├── Materials/                 # Environment, Furniture, FX, Objects
│   │   │   ├── Models/                    # Kitchen, Dining, PC
│   │   │   └── Textures/                  # Rooms
│   │   ├── Audio/                         # Voice and sound effects
│   │   ├── Prefabs/                       # Avatar, Environment, Interactables, UI, XR
│   │   ├── Resources/
│   │   ├── Scenes/
│   │   │   ├── Main/                      # HorizonVR_Base: player, menu, lighting
│   │   │   ├── Scenarios/                 # Kitchen and PCAssembly
│   │   │   └── Sandbox/                   # draft rooms only
│   │   ├── ScriptableObjects/             # Actions, Personas, Scenarios
│   │   ├── Scripts/
│   │   ├── Settings/                      # Input, Rendering
│   │   └── Tests/                         # EditMode, PlayMode
│   ├── Editor/                            # room builder, snapper, shell verifier
│   └── ThirdParty/                        # Unity template content
├── Packages/                              # Unity packages
├── ProjectSettings/                       # Unity 6000.6.10f1
├── backend/
│   └── src/horizonvr_backend/
│       ├── core/                          # settings, logging, database
│       └── modules/
│           ├── health/
│           ├── assistant/
│           ├── llm/
│           ├── speech/
│           ├── telemetry/
│           └── evaluation/
├── shared/
│   └── contracts/                         # shared request and reply schemas
├── clients/
│   └── unity/                             # Unity package that talks to the backend
├── config/
│   ├── models.yaml                        # language-model providers and profiles
│   ├── personas.yaml
│   └── eval/
│       └── cases.yaml                     # evaluation cases
├── infra/
│   └── docker-compose.yml                 # Postgres
├── Screenshots/                           # scene images
└── Makefile                               # setup, dev, test, lint, db-up, migrate
```

Unity only uses `Assets/`, `Packages/` and `ProjectSettings/`. The other folders sit next to the Unity project and do not affect it.

## Getting started

You need:

- Unity **6000.6.10f1**
- [uv](https://docs.astral.sh/uv/) and Python **3.12**
- Docker, if you want Postgres (otherwise the backend uses a local SQLite file)
- Git LFS

```bash
git lfs install
git clone git@github.com:VideoPants/HorizonVR.git
cd HorizonVR

make setup                 # install Python deps, Node tooling, copy .env.example to .env
# Add your provider API key to .env. See .env.example for the variable names. Never commit .env.

make db-up && make migrate # optional Postgres. Skip this to use SQLite.
make dev                   # backend at http://127.0.0.1:8000  (API docs at /docs)
```

Open the repository root in Unity Hub with editor 6000.6.10f1. In the Editor, choose **HorizonVR > Scenes > Open Base + Kitchen** (or **Open Base + PC Assembly**), then press Play. You can also open `Assets/_Project/Scenes/Main/HorizonVR_Base.unity` and pick a scenario from the in-game menu.

In the Editor the backend URL is `http://127.0.0.1:8000`. Hold V and speak, or type in the box and press Enter.

### Meta Quest

1. Put the headset and the laptop on the same Tailscale network.
2. In `Assets/_Project/Resources/HorizonVR/BackendSettings.asset`, set `deviceUrl` to `http://<laptop-tailscale-ip>:8000`.
3. Start the backend with `make dev` (it already listens on `0.0.0.0:8000`).
4. In Unity run **HorizonVR > Quest > 1. Configure for Meta Quest**, then **2. Build Quest APK**. The APK is written to `~/HorizonVR-builds/HorizonVR-Quest.apk`.

## Creating or updating an environment

Build rooms in the current `_Project` folders, not in older paths or leftover scenes. A room created in the wrong place will not load in the playable scenes and is hard to merge later.

1. Run `git pull origin main` and start your branch from the latest `main`.
2. Put room assets only under `Assets/_Project/Art/...` — materials in `Art/Materials/Environment/Rooms`, textures in `Art/Textures/Rooms`, models in `Art/Models/`.
3. Put draft room scenes under `Assets/_Project/Scenes/Sandbox/`. Keep the playable scenes in `Scenes/Main` and `Scenes/Scenarios`.
4. Do not move or rename existing folders, or the Base / Kitchen / PCAssembly scenes, without telling the team first.
5. Keep this scene hierarchy:

   - `Environment` — `Shell`, `Exterior`, `Clutter`, `PlayArea`, `Lighting`
   - `Station_*` — `Furniture`, `TaskObjects`, `StepBoard`, `DoneButton`
   - `*Runtime`, `PlayerSpawn`, `NavMesh`

6. Do not change object IDs such as `KT01_Tomato` or `PU01_CPU`. The Unity code and the backend look them up by those names.
7. Use the editor menus, then bake lighting and the NavMesh:

   - **HorizonVR > Build Environment Rooms**
   - **HorizonVR > Snap Props To Surfaces** and **Verify Props On Surfaces**
   - **HorizonVR > Verify Room Shell** and **Audit Scale**
   - **HorizonVR > Scenarios > Bake NavMesh (open scenarios)**

8. Commit each asset together with its `.meta` file. Move files in the Unity Editor, or `git mv` the file and the `.meta` together.
9. Test in Play mode before opening a pull request.

## Branching

- `main` is the shared branch. Never force-push it.
- Start work from the latest `main`:

  ```bash
  git checkout main
  git pull origin main
  git checkout -b feature/<name>
  ```

  A branch named `<your-name>/<topic>` is also fine.
- Pull `origin/main` into your branch often.
- Keep pull requests small. Merge through a pull request on GitHub, not by pushing straight to `main`.
- After the pull request is merged:

  ```bash
  git checkout main
  git pull origin main
  git branch -d feature/<name>
  ```
