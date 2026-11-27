namespace HorizonVR.Scenarios
{
    /// <summary>
    /// Scene names (file name without extension) of the base scene and the scenario scenes.
    /// All of them are listed in Build Settings, base first. Keep in sync with Assets/_Project/Scenes.
    /// </summary>
    public static class ScenarioScenes
    {
        /// <summary>Shared room, lighting, player camera and the AVATAR01_Assistant. Always loaded.</summary>
        public const string Base = "HorizonVR_Base";

        /// <summary>Cooking scenario: Station_Cooking (KW01_Sink, KB01_Bowl, ...) and the cooking floor zone.</summary>
        public const string Kitchen = "Kitchen";

        /// <summary>PC assembly scenario: Station_ComputerAssembly (PW01_Workbench, PU01_CPU, ...) and its floor zone.</summary>
        public const string PCAssembly = "PCAssembly";

        public static readonly string[] Scenarios = { Kitchen, PCAssembly };
    }
}
