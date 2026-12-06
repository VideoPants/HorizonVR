namespace HorizonVR.Scenarios.Cooking
{
    /// <summary>Stable kitchen IDs from D3 (cooking start state K0).</summary>
    public static class CookingIds
    {
        public const string Tomato = "KT01_Tomato";
        public const string Cucumber = "KC01_Cucumber";
        public const string Lettuce = "KL01_Lettuce";
        public const string Eggs = "KE01_Eggs";
        public const string Cheese = "KH01_Cheese";
        public const string Bowl = "KB01_Bowl";
        public const string Spoon1 = "KS01_Spoon";
        public const string Spoon2 = "KS02_Spoon";
        public const string Sink = "KW01_Sink";
        public const string PreparationArea = "KZ01_PreparationArea";
        public const string Stove = "KA01_Appliance_Stove";
        public const string Counter = "CT01_InstructionTable";
        public const string DoneButton = "KD01_DoneButton";

        public static readonly string[] SaladVegetables = { Tomato, Cucumber, Lettuce };
        public static readonly string[] Spoons = { Spoon1, Spoon2 };
    }
}
