using System;
using Simpiens.Narrative;

namespace Simpiens.Presentation.Cutscenes
{
    /// <summary>
    /// Relationship milestone dynamic scenes (Epic LIFE-2, L6.6, Q10): plays a short warm two-actor exchange
    /// when two crawlers become partners in a charted sector.
    /// </summary>
    public static class BondScenes
    {
        public const string First = "first";
        public const string Second = "second";
        public const long CooldownTicks = 600;

        public static readonly CutsceneScript PartnerFormedScript = new CutsceneBuilder("partner-formed", CutsceneKind.Dynamic)
            .Actors(First, Second)
            .Focus(First)
            .Say(First, "I'm glad it's you, out here in the dark.")
            .Say(Second, "Same. Stay close - we'll see this floor through together.")
            .Build();

        public static SceneTrigger Partnerships() =>
            SceneTrigger.OnInteraction(PartnerFormedScript, once: false, cooldownTicks: CooldownTicks, ChronicleEventType.PartnerFormed);

        public static void AddTo(SceneDirector director)
        {
            if (director == null) throw new ArgumentNullException(nameof(director));
            director.Add(Partnerships());
        }
    }
}
