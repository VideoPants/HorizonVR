namespace HorizonVR.Scenarios.PCAssembly
{
    /// <summary>Stable PC assembly IDs (the parts already in PCAssembly.unity, report start state P0).</summary>
    public static class PCAssemblyIds
    {
        public const string Workbench = "PW01_Workbench";
        public const string Motherboard = "PM01_Motherboard";
        public const string Cpu = "PU01_CPU";
        public const string Ram1 = "PR01_RAM_Stick";
        public const string Ram2 = "PR02_RAM_Stick";
        public const string Ssd = "PD01_SSD";
        public const string Fan = "PF01_CaseFan";
        public const string Gpu = "PG01_GPU";
        public const string PowerSupply = "PS01_PowerSupply";
        public const string Case = "PK01_PCCase";

        public static readonly string[] RamSticks = { Ram1, Ram2 };
        public static readonly string[] CaseParts = { PowerSupply, Fan };
        public static readonly string[] Cards = { Gpu, Ssd };

        public static readonly (string id, string type)[] Parts =
        {
            (Motherboard, "motherboard"), (Cpu, "cpu"), (Ram1, "ram"), (Ram2, "ram"), (Ssd, "ssd"), (Fan, "fan"),
            (Gpu, "gpu"), (PowerSupply, "psu"), (Case, "case"),
        };
    }
}
