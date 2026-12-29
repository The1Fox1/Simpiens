using System;
using Simpiens.Core.Session;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// What the dashboard reads, and the two queues it writes to: the player's influence on the simulation, and the
    /// host's commands (speed, pause, save, load, switch). Any of them may be null (tests); the models then show nothing
    /// and send nothing.
    /// </summary>
    public sealed class DashboardContext
    {
        public DashboardContext(
            ISimulationManager simulation = null,
            ISimulationClock clock = null,
            IWorldRegistry registry = null,
            ISectorRegistry sectors = null,
            IAgentIdentityService identity = null,
            INarrativeChronicleService chronicle = null,
            INarrativeFormatter formatter = null,
            IPlayerInterventionService intervention = null,
            ISaveGameService saveGame = null,
            ISessionSwitcher sessions = null,
            IHostCommands hostCommands = null,
            Simpiens.Core.Session.IDepartedRoll departed = null,
            SessionHost host = null)
        {
            Host = host;
            Departed = departed;
            HostCommands = hostCommands;
            SaveGame = saveGame;
            Sessions = sessions;
            Simulation = simulation;
            Clock = clock;
            Registry = registry;
            Sectors = sectors;
            Identity = identity;
            Chronicle = chronicle ?? simulation?.Chronicle;
            Formatter = formatter;
            Intervention = intervention;
            Zones = new FacilityZoneService(sectors);
        }

        /// <summary>
        /// The context of a composed simulation (<c>LocalSimulation.Services</c>). It requires every service the game
        /// always has (review U4), so a wiring mistake fails here, at start, instead of showing an empty panel; only the
        /// save slot and the host's commands are optional. The constructor, where anything may be null, is for unit tests.
        /// </summary>
        public static DashboardContext From(IServiceProvider services, ISaveGameService saveGame = null, IHostCommands hostCommands = null)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            T Need<T>() where T : class => services.GetService(typeof(T)) as T
                ?? throw new InvalidOperationException($"The dashboard needs {typeof(T).Name}, and the simulation's services have none.");
            return new DashboardContext(Need<ISimulationManager>(), Need<ISimulationClock>(), Need<IWorldRegistry>(), Need<ISectorRegistry>(),
                Need<IAgentIdentityService>(), Need<INarrativeChronicleService>(), Need<INarrativeFormatter>(), Need<IPlayerInterventionService>(),
                saveGame ?? services.GetService(typeof(ISaveGameService)) as ISaveGameService, Need<ISessionSwitcher>(), hostCommands,
                services.GetService(typeof(Simpiens.Core.Session.IDepartedRoll)) as Simpiens.Core.Session.IDepartedRoll,
                services.GetService(typeof(SessionHost)) as SessionHost);
        }

        public ISimulationManager Simulation { get; }

        /// <summary>The session host for floor queries and descent preview (Epic 12, D3.1); null in unit tests.</summary>
        public SessionHost Host { get; }

        /// <summary>Everyone who has left, the dead with their causes (Epic 10 Part 3, K5.8c: the dossier of the dead); null in unit tests.</summary>
        public Simpiens.Core.Session.IDepartedRoll Departed { get; }
        public ISimulationClock Clock { get; }
        public IWorldRegistry Registry { get; }
        public ISectorRegistry Sectors { get; }
        public IAgentIdentityService Identity { get; }
        public INarrativeChronicleService Chronicle { get; }
        public INarrativeFormatter Formatter { get; }

        /// <summary>The player's commands go here, and only here (ROADMAP §1A.1).</summary>
        public IPlayerInterventionService Intervention { get; }

        /// <summary>The host's commands go here: speed, pause, save, load and switch (review D3).</summary>
        public IHostCommands HostCommands { get; }

        public FacilityZoneService Zones { get; }

        /// <summary>
        /// Names carry the entity's debug name ("[SwarmAgent_0]") (Epic UI-Beta B5): development builds only, set by the
        /// host. Off in tests and the pinned image, so renders don't depend on the build.
        /// </summary>
        public bool ShowDebugIds { get; set; }

        /// <summary>" [SwarmAgent_0]" when <see cref="ShowDebugIds"/>, else nothing: what follows a crawler's name.</summary>
        public string DebugSuffix(string debugName) => ShowDebugIds && !string.IsNullOrEmpty(debugName) ? " [" + debugName + "]" : string.Empty;

        /// <summary>The player-chosen outpost name shown in the header bar (Epic SHELL, SHL-2, D4).</summary>
        public string OutpostName { get; set; } = Simpiens.Core.Session.SessionHost.DefaultOutpostName;

        /// <summary>The quick-save slot, if the host gives one.</summary>
        public ISaveGameService SaveGame { get; }

        /// <summary>The registered sessions (the Dev Map only in development builds).</summary>
        public ISessionSwitcher Sessions { get; }

        /// <summary>The stall <paramref name="stallId"/>, if it is open.</summary>
        public bool TryGetStall(EntityId stallId, out Simpiens.Simulation.Economy.TradeStallData stall)
        {
            var stalls = Simulation?.ActiveStalls;
            for (int i = 0; stalls != null && i < stalls.Count; i++)
            {
                if (stalls[i].StallEntityId != stallId) continue;
                stall = stalls[i];
                return true;
            }
            stall = default;
            return false;
        }

        /// <summary>Where a stall stands, for the player: "The stall in " and its room's name on the loaded map.</summary>
        public string StallLabel(in Simpiens.Simulation.Economy.TradeStallData stall)
        {
            string room = Sectors?.Map != null ? Sectors.GetSectorAt(stall.Position).Name : null;
            return string.IsNullOrEmpty(room) ? "The stall" : "The stall in " + room;
        }

        /// <summary>The outpost's stall (the first), if there is one.</summary>
        public bool TryGetStall(out Simpiens.Simulation.Economy.TradeStallData stall)
        {
            var stalls = Simulation?.ActiveStalls;
            if (stalls != null && stalls.Count > 0)
            {
                stall = stalls[0];
                return true;
            }
            stall = default;
            return false;
        }

        public string FriendlyName(EntityId id, string fallback) => Identity != null ? Identity.GetFriendlyName(id) : fallback;

        /// <summary>
        /// The name the dashboard shows for a crawler (Epic 11, S6.6, D36): its friendly name with its epithet, "Corrin
        /// Beetlebane"; the friendly name alone for one with none or not in the world.
        /// </summary>
        public string LegendName(EntityId id, string fallback)
        {
            string name = FriendlyName(id, fallback);
            var agent = id != default ? Registry?.GetEntity(id)?.Agent : null;
            return agent == null ? name : Simpiens.Simulation.Skills.EpithetRules.NameWith(name, EpithetOf(agent.Traits));
        }

        /// <summary>The words of the epithet <paramref name="traits"/> holds ("Beetlebane", "Ama's Avenger"); empty for none.</summary>
        public string EpithetOf(in Simpiens.Simulation.Skills.CrawlerTraits traits) => Simpiens.Simulation.Skills.EpithetRules.Words(traits, GivenNameOf);

        /// <summary>A crawler's given name by id: the living's, else the departed roll's (an avenger's epithet names the dead); "someone" for neither.</summary>
        public string GivenNameOf(EntityId id)
        {
            var agent = id != default ? Registry?.GetEntity(id)?.Agent : null;
            if (agent != null) return agent.GivenName ?? FriendlyName(id, "someone");
            var departed = Departed?.Departed;
            for (int i = departed != null ? departed.Count - 1 : -1; i >= 0; i--)
                if (departed[i].Id == id && !string.IsNullOrEmpty(departed[i].GivenName)) return departed[i].GivenName;
            return "someone";
        }
    }

    /// <summary>How a message to the player reads: Unity's green, red and amber.</summary>
    public enum FeedbackTone : byte
    {
        None = 0,
        Ok = 1,
        Error = 2,
        Notice = 3
    }

    /// <summary>A line of feedback under a form.</summary>
    public readonly struct Feedback
    {
        public readonly string Text;
        public readonly FeedbackTone Tone;

        public Feedback(string text, FeedbackTone tone)
        {
            Text = text;
            Tone = tone;
        }

        public static readonly Feedback None = new Feedback(string.Empty, FeedbackTone.None);
    }
}
