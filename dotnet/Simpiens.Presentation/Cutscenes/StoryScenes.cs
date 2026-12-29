using Simpiens.Entities;

namespace Simpiens.Presentation.Cutscenes
{
    /// <summary>
    /// The story's hard cutscenes, played by the game when the world reaches them (Epic 10 Part 3, K10.5d): placeholder lines
    /// until the narrative work (Epic N) writes them. The client plays each once a session (<c>ClientOptions.StoryScenes</c>).
    /// </summary>
    public static class StoryScenes
    {
        /// <summary>The breach (Q13: "told by the chronicle and a hard cutscene"): the Gatekeeper fallen, the gate open on the dark.</summary>
        public static CutsceneScript Breach { get; } = new CutsceneBuilder("story-breach", CutsceneKind.Hard)
            .Character("guild", "The guild", AgentVisualState.Defiant)
            .Backdrop(CutsceneArt.OldStair)
            .Enter("guild", StageSlot.Left)
            .Say("guild", "The Gatekeeper is down. The old gate stands open.")
            .Pose("guild", AgentVisualState.Thinking)
            .Say("guild", "Stairs, going down. Further than any lamp of ours can reach.")
            .Wait(0.4f)
            .Pose("guild", AgentVisualState.Idle)
            .Say("guild", "Whatever lives below has heard us knocking.")
            .Build();

        /// <summary>Relocating the outpost one-way down to Floor 2: The Sunken Galleries (Epic 12, D3.3).</summary>
        public static CutsceneScript Descent { get; } = new CutsceneBuilder("story-descent", CutsceneKind.Hard)
            .Character("guild", "The guild", AgentVisualState.Rallying)
            .Backdrop(CutsceneArt.Descent)
            .Enter("guild", StageSlot.Left)
            .Say("guild", "The lanterns are packed, the stall is struck, and the roll is called.")
            .Pose("guild", AgentVisualState.Idle)
            .Say("guild", "Ahead lie The Sunken Galleries. Cold stone, richer veins, and no road back.")
            .Wait(0.35f)
            .Pose("guild", AgentVisualState.Defiant)
            .Say("guild", "Light the torches. We build the next outpost below.")
            .Build();

        /// <summary>Defeating the Warden of the Deep and conquering The Sunken Galleries (Epic 12, D3.3).</summary>
        public static CutsceneScript Victory { get; } = new CutsceneBuilder("story-victory", CutsceneKind.Hard)
            .Character("guild", "The guild", AgentVisualState.Defiant)
            .Backdrop(CutsceneArt.Victory)
            .Enter("guild", StageSlot.Left)
            .Say("guild", "The Warden of the Deep is broken! The final sanctum falls silent.")
            .Pose("guild", AgentVisualState.Idle)
            .Say("guild", "From the Upper Outpost to the Sunken Galleries, every name here earned its place.")
            .Wait(0.35f)
            .Say("guild", "Raise the banners. Tonight, the legend belongs to us.")
            .Build();
    }
}
