import ael
import ael.impl
import ael.ref

# Luau Engine's first architecture spec. Keep it small: enforce the layer rules
# every agent needs, then grow operations, invariants, and verifier bindings as
# the architecture stabilizes.

ael.Requirement("layered_runtime_architecture") {
    title = "Layered runtime architecture"
    statement = "Scene, runtime, assets, engine services, gameplay composition, editor, tools, and samples depend inward through stable layers rather than forming cyclic or editor-first coupling."
    rationale = "The engine must remain usable headless, in tools, and inside the editor without dragging editor or harness dependencies into the runtime."
}

ael.Requirement("headless_engine_operation") {
    title = "Headless engine operation"
    statement = "Core runtime, rendering extraction, gameplay simulation, networking, scripting, physics, and audio remain operable without the Avalonia editor shell."
    rationale = "Tests, MCP tools, scene runners, and future exported games use the engine without editor infrastructure."
}

ael.Decision("foundation_services_composition_shell_layers") {
    title = "Foundation, services, composition, and shell layers"
    statement = "Foundation projects (Scene, Runtime, Assets) do not depend on engine services, gameplay composition, editor, tools, or samples. Engine services do not depend on gameplay or shell code. Gameplay composition does not depend on the shell."
    rationale = "Preserves a one-way runtime dependency graph while allowing the editor and tools to compose the complete engine."
    governs = [
        ref.component("foundation")
        ref.component("services")
        ref.component("composition")
        ref.component("shell")
    ]
    rejected_alternatives = {
        editor_first_wiring = "Editor-first coupling makes headless tests, exported games, and automation depend on Avalonia infrastructure."
        unrestricted_project_references = "Unrestricted references let low-level scene and runtime code accrete gameplay, networking, rendering, and editor dependencies until the engine can no longer be embedded."
    }
}

ael.Invariant("scene_document_is_core_dependency") {
    title = "Scene document stays at the dependency root"
    statement = "The scene document and component model remain independent of rendering, physics, audio, networking, scripting, gameplay, editor, and tool implementations."
    rationale = "Serialization, undo, replication, validation, and editor operations all depend on stable scene data; implementation systems must adapt to it rather than the reverse."
    category = "consistency"
    scope = [ref.component("scene_core")]
}

ael.Component("foundation") {
    title = "Runtime foundation"
    statement = "Scene data, runtime input and loop primitives, and asset registration form the dependency root of the engine."
    forbids = [
        ael.Forbid(ref.component("services")) { per = [ref.decision("foundation_services_composition_shell_layers")] }
        ael.Forbid(ref.component("composition")) { per = [ref.decision("foundation_services_composition_shell_layers")] }
        ael.Forbid(ref.component("shell")) { per = [ref.decision("foundation_services_composition_shell_layers")] }
    ]
    satisfies = [
        ref.requirement("layered_runtime_architecture")
        ref.requirement("headless_engine_operation")
    ]
}

ael.Component("services") {
    title = "Engine services"
    statement = "Rendering, physics, audio, scripting, and networking systems implement engine capabilities over the runtime foundation."
    forbids = [
        ael.Forbid(ref.component("composition")) { per = [ref.decision("foundation_services_composition_shell_layers")] }
        ael.Forbid(ref.component("shell")) { per = [ref.decision("foundation_services_composition_shell_layers")] }
    ]
    satisfies = [
        ref.requirement("layered_runtime_architecture")
        ref.requirement("headless_engine_operation")
    ]
}

ael.Component("composition") {
    title = "Gameplay composition"
    statement = "Gameplay wires scene, scripts, physics, audio, rendering, input, and networking into live play sessions without depending on editor or tool shells."
    forbids = [
        ael.Forbid(ref.component("shell")) { per = [ref.decision("foundation_services_composition_shell_layers")] }
    ]
    satisfies = [
        ref.requirement("layered_runtime_architecture")
        ref.requirement("headless_engine_operation")
    ]
}

ael.Component("shell") {
    title = "Editor, tools, and samples"
    statement = "Avalonia editor projects, command-line tools, MCP adapters, validation harnesses, and sample games compose the engine for people and automation."
}

ael.Component("scene_core") {
    title = "Scene document and components"
    parent = ref.component("foundation")
    statement = "Serializable scene documents, object hierarchy, components, validation, and scene-level value types."
    preserves = [ref.invariant("scene_document_is_core_dependency")]
}

ael.Component("runtime_base") {
    title = "Runtime base"
    parent = ref.component("foundation")
    statement = "Input state, game time, fixed-step loop primitives, and runtime context shared by headless and interactive hosts."
}

ael.Component("assets") {
    title = "Asset database and importers"
    parent = ref.component("foundation")
    statement = "GUID-tracked asset registration, metadata, import pipelines, and asset data types."
}

ael.Component("rendering") {
    title = "Rendering"
    parent = ref.component("services")
    statement = "Scene render extraction, GPU resources, post-processing, text, sprites, tilemaps, and image output."
}

ael.Component("physics") {
    title = "Physics"
    parent = ref.component("services")
    statement = "2D and 3D physics worlds, collision events, queries, and physics synchronization."
}

ael.Component("audio") {
    title = "Audio"
    parent = ref.component("services")
    statement = "OpenAL audio devices, clips, voices, spatial audio, and silent test output."
}

ael.Component("scripting") {
    title = "Luau scripting"
    parent = ref.component("services")
    statement = "Managed Luau runtime API and the narrow native bridge used to execute sandboxed scripts."
}

ael.Component("networking_core") {
    title = "Co-op networking"
    parent = ref.component("services")
    statement = "LiteNetLib sessions, encrypted handshakes, transform replication, shared state, host migration, and NAT introduction."
}

ael.Component("networking_steam") {
    title = "Steam networking"
    parent = ref.component("services")
    statement = "Steam lobby and peer-to-peer transport integration for small co-op sessions."
}

ael.Component("gameplay") {
    title = "Gameplay runtime"
    parent = ref.component("composition")
    statement = "ECS world execution, script game systems, play sessions, input application, and runtime system ordering."
}

ael.Component("editor") {
    title = "Editor"
    parent = ref.component("shell")
    statement = "Avalonia editor shell, editor view models, scene editing services, inspector, hierarchy, viewport, and headless editor support."
}

ael.Component("tools") {
    title = "Tools and automation"
    parent = ref.component("shell")
    statement = "Scene runners, renderers, MCP server, NAT introducer, Steam smoke tests, and stack validation harnesses."
}

ael.Component("samples") {
    title = "Sample games"
    parent = ref.component("shell")
    statement = "Starter, Coin Run, and Sky Hop sample projects and their Luau gameplay scripts."
}

impl.Bind(ref.component("scene_core")) {
    owns = [impl.glob("src/LuauEngine.Scene/**", purpose = "Scene document model, components, serialization, and validation.")]
}

impl.Bind(ref.component("runtime_base")) {
    owns = [impl.glob("src/LuauEngine.Runtime/**", purpose = "Runtime loop, input, and timing primitives.")]
}

impl.Bind(ref.component("assets")) {
    owns = [impl.glob("src/LuauEngine.Assets/**", purpose = "Asset database, metadata, importers, and asset data.")]
}

impl.Bind(ref.component("rendering")) {
    owns = [impl.glob("src/LuauEngine.Rendering/**", purpose = "Scene extraction, GPU rendering, post-processing, text, and image output.")]
}

impl.Bind(ref.component("physics")) {
    owns = [impl.glob("src/LuauEngine.Physics/**", purpose = "2D and 3D physics simulation and collision queries.")]
}

impl.Bind(ref.component("audio")) {
    owns = [impl.glob("src/LuauEngine.Audio/**", purpose = "OpenAL audio playback, output devices, and silent test backend.")]
}

impl.Bind(ref.component("scripting")) {
    owns = [
        impl.glob("src/LuauEngine.Scripting/**", purpose = "Managed Luau runtime API.")
        impl.glob("native/luau-bridge/**", purpose = "Native Luau VM bridge and C ABI.")
    ]
}

impl.Bind(ref.component("networking_core")) {
    owns = [impl.glob("src/LuauEngine.Networking/**", purpose = "Encrypted co-op transport, replication, migration, and NAT introduction.")]
}

impl.Bind(ref.component("networking_steam")) {
    owns = [impl.glob("src/LuauEngine.Networking.Steam/**", purpose = "Steam lobby and peer-to-peer transport integration.")]
}

impl.Bind(ref.component("gameplay")) {
    owns = [impl.glob("src/LuauEngine.Gameplay/**", purpose = "ECS runtime, script systems, play sessions, and gameplay composition.")]
}

impl.Bind(ref.component("editor")) {
    owns = [
        impl.glob("src/LuauEngine.Editor/**", purpose = "Avalonia editor shell.")
        impl.glob("src/LuauEngine.Editor.Core/**", purpose = "Editor view models and scene editing services.")
        impl.glob("src/LuauEngine.Editor.Headless/**", purpose = "Headless editor infrastructure.")
    ]
}

impl.Bind(ref.component("tools")) {
    owns = [impl.glob("tools/**", purpose = "Command-line scene tools, MCP adapter, validation, and smoke harnesses.")]
}

impl.Bind(ref.component("samples")) {
    owns = [impl.glob("samples/**", purpose = "Sample game projects and Luau scripts.")]
}
