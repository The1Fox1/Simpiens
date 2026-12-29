using Simpiens.Presentation.Art.People;
using Simpiens.Simulation;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// Plain-language world hover tooltips for crawlers, creatures, stalls, workshops/stations, and building signs (Epic UI-6, UI6-2).
    /// Reads simulation snapshots; writes nothing.
    /// </summary>
    public static class MapHoverTexts
    {
        public static string Describe(DashboardContext context, WorldViewFrame frame, EntityId id, MoodTracker moods = null)
        {
            if (context == null || id == default) return string.Empty;

            // Entity (crawler or creature)
            var node = context.Registry?.GetEntity(id);
            if (node?.Agent != null)
            {
                var agent = node.Agent;
                string name = context.LegendName(node.Id, node.Name);
                if (agent.IsDrifter)
                {
                    string arch = Simpiens.Simulation.Life.DrifterArchetypeTable.DisplayNameOf(agent.Life.DrifterArchetype);
                    if (arch != "Drifter") name = $"{name} ({arch})";
                }
                string doing = agent.HasActivePlan && agent.ActivePlan.CurrentAction != null
                    ? PlanText.Action(agent.ActivePlan.CurrentAction)
                    : SectorPanelModel.ActivityOf(agent);
                var tracker = moods ?? new MoodTracker();
                var portrait = PortraitKey.Of(node.Id, agent, tracker, context.Clock?.CurrentTick ?? 0);
                string mood = DossierModel.MoodText(portrait.Mood, agent.Health, agent.IsDowned);
                return Invariant($"{name} · {doing}\n{mood}");
            }

            if (node?.Creature != null)
            {
                var creature = node.Creature;
                var kind = creature.Definition;
                if (kind == null) return string.Empty;
                string name = creature.IsNamed ? context.FriendlyName(creature.Id, kind.DisplayName) : kind.DisplayName;
                int hour = DayClock.HourOfDay(context.Clock?.CurrentTick ?? 0);
                string badge = InspectorModel.BadgeOf(creature.Mode, kind, creature.IsNamed, hour);
                float pct = creature.MaxHealth > 0f ? 100f * creature.Health / creature.MaxHealth : 0f;
                return Invariant($"{name} ({badge}) · Health {pct:F0}%");
            }

            // Stall
            if (frame != null)
            {
                for (int i = 0; i < frame.StallCount; i++)
                {
                    ref readonly var stall = ref frame.Stall(i);
                    if (stall.StallEntityId == id)
                        return Invariant($"Outpost Stall · {stall.TreasuryGold}g treasury\nClick to set prices");
                }
            }

            // Station
            if (frame != null && StationPick.TryIndex(id, frame, out int stationIndex))
            {
                ref readonly var st = ref frame.Station(stationIndex);
                var row = StationTable.Get(st.Kind);
                string title = row.Title;
                string state = st.Built ? "Standing" : "Empty plot";
                string action = row.Work == StationWork.Practise
                    ? "Click to open training yard"
                    : (row.Work == StationWork.Serve || context.Simulation?.Workshops?.IsBusinessStation(stationIndex) == true)
                        ? "Click to inspect venue"
                        : "Click to open workshop";
                return Invariant($"{title} · {state}\n{action}");
            }

            // Caravan merchant (Epic LIFE-3, L8.3, A2)
            if (frame != null && CaravanPick.IsCaravan(id) && frame.Caravan.IsOnTheMap)
            {
                var persona = Simpiens.Simulation.Economy.CaravanPersona.For(context.Simulation?.Seed ?? 0UL);
                return Invariant($"{persona.Name} ({persona.Title})\nClick to inspect trade goods");
            }

            // Building sign
            var map = context.Sectors?.Map;
            if (map != null && BuildingPick.TryIndex(id, map, out int buildingIndex))
            {
                var building = map.Buildings[buildingIndex];
                string title = BuildingTable.Get(building.Kind).Title;
                int beauty = context.Simulation?.Decor?.BeautyOf(buildingIndex) ?? frame?.BeautyOf(buildingIndex) ?? 0;
                return Invariant($"{title} · Beauty {beauty:+0;-0;0}\nClick to inspect building");
            }

            // Descent Gate (Epic 12, D3.1)
            if (map != null && GatePick.TryIndex(id, map, out _))
            {
                bool breached = frame?.GateBreached ?? ((context.Simulation?.WorldFlags ?? 0) & Simpiens.Simulation.World.WorldFlags.GateBreached) != 0;
                if (!breached)
                    return "Descent Gate · Sealed\nDefeat the floor guardian to unseal";
                if (context.Host != null && context.Host.CanDescend(out var next, out _))
                    return $"Descent Gate · Open\nClick to prepare descent to {next.DisplayName}";
                return "Final Gate · Breached\nThe sanctum stands conquered";
            }

            return string.Empty;
        }
    }
}
