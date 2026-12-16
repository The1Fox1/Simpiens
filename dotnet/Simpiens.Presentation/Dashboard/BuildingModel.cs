using System;
using System.Collections.Generic;
using Simpiens.Intervention;
using Simpiens.Presentation.Art.People;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>One hand working inside a business building (Epic PLACES plan 4, W.3, D11).</summary>
    public sealed class BuildingStaffRow
    {
        public EntityId CrawlerId { get; internal set; }
        public string Name { get; internal set; } = string.Empty;
        public string Role { get; internal set; } = string.Empty;
        public bool HasPortrait { get; internal set; }
        public PortraitKey Portrait { get; internal set; }
    }

    /// <summary>One station standing inside a building, clickable to open the station window (W.3, D11).</summary>
    public sealed class BuildingStationRow
    {
        public int StationIndex { get; internal set; }
        public string Name { get; internal set; } = string.Empty;
        public bool Built { get; internal set; }
        public string Status { get; internal set; } = string.Empty;
    }

    /// <summary>One decor piece the player may buy for an empty slot in the building (W.3, D11).</summary>
    public sealed class DecorOptionRow
    {
        public DecorKind Kind { get; internal set; }
        public string Title { get; internal set; } = string.Empty;
        public string ButtonLabel { get; internal set; } = string.Empty;
        public ushort Price { get; internal set; }
        public sbyte Beauty { get; internal set; }
        public bool Lights { get; internal set; }
        public bool CanBuy { get; internal set; }
        public string RefuseReason { get; internal set; } = string.Empty;
    }

    /// <summary>One decor slot of a building: its place, its piece (or empty) and the player's buy / take-out options (W.3, D11).</summary>
    public sealed class DecorSlotRow
    {
        private readonly List<DecorOptionRow> _options = new List<DecorOptionRow>(6);

        public int SlotIndex { get; internal set; }
        public DecorPlace Place { get; internal set; }
        public string PlaceLabel { get; internal set; } = string.Empty;
        public DecorKind Piece { get; internal set; }
        public string Summary { get; internal set; } = string.Empty;
        public bool CanTakeOut { get; internal set; }
        public IReadOnlyList<DecorOptionRow> Options => _options;
        internal List<DecorOptionRow> OptionList => _options;
    }

    /// <summary>
    /// The building window (Epic PLACES plan 4, W.3, D11): one building at a time (Tavern Hall, Bunkhouse, Barracks, Empty Lot),
    /// its owner and staff when a business, the stations it hosts (a click opens the station window), its computed beauty with its
    /// reason ("Two lanterns, a rug: pleasant"), and its decor slots with the player's buy and take-out commands. Views decide nothing.
    /// </summary>
    public sealed class BuildingModel : IDashboardWindow
    {
        private const string Source = "Player";

        private readonly DashboardContext _context;
        private readonly MoodTracker _moods;
        private readonly List<BuildingStaffRow> _staff = new List<BuildingStaffRow>(4);
        private readonly List<BuildingStationRow> _stations = new List<BuildingStationRow>(4);
        private readonly List<DecorSlotRow> _slots = new List<DecorSlotRow>(8);

        internal BuildingModel(DashboardContext context, MoodTracker moods = null)
        {
            _context = context;
            _moods = moods ?? new MoodTracker();
        }

        private MapDefinition Map => _context.Sectors?.Map;
        public bool IsOpen { get; private set; }
        public int Index { get; private set; }
        public int BuildingCount => Map?.Buildings.Count ?? 0;

        /// <summary>A building's tab: "Tavern Hall", "Bunkhouse", "Empty Lot", "Barracks".</summary>
        public string TabName(int index)
            => (uint)index < (uint)BuildingCount ? BuildingTable.Get(Map.Buildings[index].Kind).Title : string.Empty;

        public string Title { get; private set; } = string.Empty;
        public string ZoneName { get; private set; } = string.Empty;
        public string Description { get; private set; } = string.Empty;
        public bool IsBusiness { get; private set; }
        public bool IsLot { get; private set; }
        public string OwnerLine { get; private set; } = string.Empty;
        public string StaffNote { get; private set; } = string.Empty;
        public IReadOnlyList<BuildingStaffRow> Staff => _staff;
        public IReadOnlyList<BuildingStationRow> Stations => _stations;
        public int Beauty { get; private set; }
        public string BeautyBand { get; private set; } = string.Empty;
        public string BeautyReason { get; private set; } = string.Empty;
        public IReadOnlyList<DecorSlotRow> Slots => _slots;
        public Feedback Feedback { get; private set; } = Feedback.None;

        public void Open(int index = -1)
        {
            IsOpen = true;
            Feedback = Feedback.None;
            if ((uint)index < (uint)BuildingCount) Index = index;
            else if ((uint)Index >= (uint)BuildingCount) Index = 0;
            Refresh();
        }

        public void Show(int index)
        {
            if ((uint)index >= (uint)BuildingCount || index == Index) return;
            Index = index;
            Feedback = Feedback.None;
            Refresh();
        }

        public void Close() => IsOpen = false;

        public void Refresh()
        {
            var map = Map;
            if (!IsOpen || map == null || map.Buildings.Count == 0) return;
            if ((uint)Index >= (uint)map.Buildings.Count) Index = 0;

            var building = map.Buildings[Index];
            var kindRow = BuildingTable.Get(building.Kind);
            Title = building.IsLot ? kindRow.Title : "The " + kindRow.Title;
            ZoneName = map.TryGetSector(building.SectorId, out var sector) ? sector.Name : string.Empty;
            Description = kindRow.Description;
            IsBusiness = kindRow.IsBusiness;
            IsLot = building.IsLot;

            RefreshBusiness(building, kindRow);
            RefreshStations(map);
            RefreshBeautyAndDecor(map);
        }

        private void RefreshBusiness(in BuildingDefinition building, BuildingKindDefinition kindRow)
        {
            _staff.Clear();
            OwnerLine = string.Empty;
            StaffNote = string.Empty;
            if (!kindRow.IsBusiness) return;

            var businesses = _context.Simulation?.Businesses;
            int biz = businesses != null ? businesses.IndexOfBuilding(Index) : -1;
            EntityId ownerId = biz >= 0 ? businesses[biz].Owner : default;
            if (ownerId == default)
            {
                OwnerLine = Invariant($"No {kindRow.OwnerWord} yet.");
                StaffNote = "Draws an owner at dawn.";
                return;
            }
            string ownerName = _context.FriendlyName(ownerId, DossierModel.UnknownName);
            OwnerLine = Invariant($"{Capital(kindRow.OwnerWord)}: {ownerName}");
            if (biz >= 0) OwnerLine += Invariant($" · Till {businesses[biz].Account.TreasuryGold}g");

            uint now = (uint)(_context.Clock?.CurrentTick ?? 0);
            AddStaffMember(ownerId, Capital(kindRow.OwnerWord), now);
            var workshops = _context.Simulation?.Workshops;
            if (workshops != null)
            {
                for (int i = 0; i < workshops.Artisans.Count; i++)
                {
                    var contract = workshops.Artisans[i];
                    if (contract.ForPatron || contract.CrawlerId == ownerId) continue;
                    if (businesses == null || businesses.IndexOfStation(contract.StationIndex) != biz) continue;
                    var stationKind = _context.Simulation.Workshops[contract.StationIndex].Kind;
                    string role = Capital(StationTable.Get(stationKind).HandWord);
                    AddStaffMember(contract.CrawlerId, role, now);
                }
            }
            if (_staff.Count <= 1) StaffNote = "No hired staff yet.";
        }

        private void AddStaffMember(EntityId crawlerId, string role, uint now)
        {
            var node = _context.Registry?.GetEntity(crawlerId);
            var agent = node?.Agent;
            bool hasPortrait = agent != null && agent.Look.IsComplete;
            _staff.Add(new BuildingStaffRow
            {
                CrawlerId = crawlerId,
                Name = node != null ? _context.FriendlyName(crawlerId, node.Name) : DossierModel.UnknownName,
                Role = role,
                HasPortrait = hasPortrait,
                Portrait = hasPortrait ? PortraitKey.Of(crawlerId, agent, _moods, now) : default,
            });
        }

        private void RefreshStations(MapDefinition map)
        {
            _stations.Clear();
            var workshops = _context.Simulation?.Workshops;
            var building = map.Buildings[Index];
            for (int i = 0; i < map.Stations.Count; i++)
            {
                var station = map.Stations[i];
                if (!building.Contains(station.Position)) continue;
                var sRow = StationTable.Get(station.Kind);
                bool built = workshops != null && workshops[i].Built;
                _stations.Add(new BuildingStationRow
                {
                    StationIndex = i,
                    Name = sRow.Title,
                    Built = built,
                    Status = built ? "Standing" : "Not yet built",
                });
            }
        }

        private void RefreshBeautyAndDecor(MapDefinition map)
        {
            var decor = _context.Simulation?.Decor;
            ReadOnlySpan<DecorKind> pieces = decor != null ? decor.Pieces : ReadOnlySpan<DecorKind>.Empty;
            Beauty = decor != null ? decor.BeautyOf(Index) : PlaceRules.Beauty(map, Index, pieces);
            BeautyBand = PlaceTexts.BeautyBand(Beauty);
            BeautyReason = PlaceTexts.BeautyReason(map, Index, pieces, Beauty);

            var tuning = _context.Simulation?.Economy?.Decor ?? DecorTuning.Default;
            bool hasStall = _context.TryGetStall(out var stall);
            uint treasury = hasStall ? stall.TreasuryGold : 0u;
            bool canAct = _context.Intervention != null;

            _slots.Clear();
            for (int s = 0; s < map.DecorSlots.Count; s++)
            {
                var slot = map.DecorSlots[s];
                if (slot.Building != Index) continue;
                var piece = s < pieces.Length ? pieces[s] : slot.Piece;
                var pieceRow = DecorTable.Get(piece);
                var row = new DecorSlotRow
                {
                    SlotIndex = s,
                    Place = slot.Place,
                    PlaceLabel = PlaceName(slot.Place),
                    Piece = piece,
                    Summary = pieceRow == null
                        ? Invariant($"[{PlaceName(slot.Place)}] Empty")
                        : Invariant($"[{PlaceName(slot.Place)}] {pieceRow.Title} · {pieceRow.Beauty:+#;-#;0} beauty{(pieceRow.Lights ? " · Light" : string.Empty)}"),
                    CanTakeOut = canAct && DecorRules.CheckTakeOut(map, pieces, s) == DecorRules.Check.Ok,
                };
                if (piece == DecorKind.None)
                {
                    foreach (var option in DecorTable.All)
                    {
                        if (!slot.Takes(option.Kind)) continue;
                        ushort price = tuning.PriceOf(option.Kind);
                        var check = DecorRules.CheckPlace(map, pieces, s, option.Kind, price, hasStall, treasury);
                        row.OptionList.Add(new DecorOptionRow
                        {
                            Kind = option.Kind,
                            Title = option.Title,
                            ButtonLabel = Invariant($"{ShortWord(option)} {price}g"),
                            Price = price,
                            Beauty = option.Beauty,
                            Lights = option.Lights,
                            CanBuy = canAct && check == DecorRules.Check.Ok,
                            RefuseReason = check == DecorRules.Check.Ok ? string.Empty : DecorRules.Describe(check, option.Kind, price),
                        });
                    }
                }
                _slots.Add(row);
            }
        }

        /// <summary>Buys <paramref name="kind"/> for decor slot <paramref name="slotIndex"/> as a typed command (D6).</summary>
        public void PlaceDecor(int slotIndex, DecorKind kind)
        {
            var map = Map;
            if (map == null || _context.Intervention == null) return;
            var decor = _context.Simulation?.Decor;
            ReadOnlySpan<DecorKind> pieces = decor != null ? decor.Pieces : ReadOnlySpan<DecorKind>.Empty;
            var tuning = _context.Simulation?.Economy?.Decor ?? DecorTuning.Default;
            ushort price = tuning.PriceOf(kind);
            bool hasStall = _context.TryGetStall(out var stall);
            var check = DecorRules.CheckPlace(map, pieces, slotIndex, kind, price, hasStall, hasStall ? stall.TreasuryGold : 0u);
            if (check != DecorRules.Check.Ok)
            {
                Feedback = new Feedback(DecorRules.Describe(check, kind, price), FeedbackTone.Error);
                return;
            }
            _context.Intervention.QueueInfluence(InfluenceEvent.CreatePlaceDecor(Source, (byte)slotIndex, kind));
            Feedback = new Feedback(Invariant($"Putting up a {DecorTable.Get(kind)?.Word ?? "decor"} for {price}g."), FeedbackTone.Ok);
        }

        /// <summary>Takes the piece out of decor slot <paramref name="slotIndex"/> as a typed command (D6).</summary>
        public void TakeOutDecor(int slotIndex)
        {
            var map = Map;
            if (map == null || _context.Intervention == null) return;
            var decor = _context.Simulation?.Decor;
            ReadOnlySpan<DecorKind> pieces = decor != null ? decor.Pieces : ReadOnlySpan<DecorKind>.Empty;
            var check = DecorRules.CheckTakeOut(map, pieces, slotIndex);
            if (check != DecorRules.Check.Ok)
            {
                Feedback = new Feedback(DecorRules.Describe(check), FeedbackTone.Error);
                return;
            }
            var row = DecorTable.Get(pieces[slotIndex]);
            _context.Intervention.QueueInfluence(InfluenceEvent.CreateTakeOutDecor(Source, (byte)slotIndex));
            Feedback = new Feedback(Invariant($"Taking out the {row?.Word ?? "decor"}."), FeedbackTone.Ok);
        }

        private static string PlaceName(DecorPlace place) => place switch
        {
            DecorPlace.Wall => "Wall",
            DecorPlace.Floor => "Floor",
            DecorPlace.Corner => "Corner",
            _ => "Slot",
        };

        private static string ShortWord(DecorKindDefinition row)
            => row.Word.StartsWith("potted ", StringComparison.OrdinalIgnoreCase) ? "Plant" : Capital(row.Word);

        private static string Capital(string word)
            => string.IsNullOrEmpty(word) ? string.Empty : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }
}
