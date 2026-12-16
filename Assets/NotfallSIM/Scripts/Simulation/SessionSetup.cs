using NotfallSIM.Core;

namespace NotfallSIM.Simulation
{
    /// <summary>Was im Hauptmenü gewählt wurde. Gilt für den nächsten Start der Schockraum-Szene.</summary>
    public static class SessionSetup
    {
        public static bool Active;
        public static string ScenarioId;      // festes Szenario oder null
        public static string RandomMechanism; // Zufallsfall aus diesem Mechanismus oder null
        public static string SandboxMechanism; // Mechanismus, mit dem die Unfall-Sandbox startet (aus der Auswahl im Hauptmenü) oder null
        public static PhysiologyMode Mode = PhysiologyMode.Textbook;
        public static bool CtInTraumaRoom;
        public static double BodyBmi;
        public static string AgeGroup = "";    // Altersstufe aus body_variants.json (kind/jugendlich/erwachsen/aelter); leer = wie im Fall
        public static string Sex = "";         // "male" | "female"; leer = wie im Fall
        public static bool NoPrehospitalAccess; // ohne liegenden Gefäßzugang starten         // Körperbau: Gewicht aus diesem BMI und der Größe des Falls; 0 = wie im Fall

        public const string MainMenuScene = "Hauptmenue";
        public const string TraumaRoomScene = "Schockraum";
        public const string CrashScene = "UnfallSandbox";
    }
}
