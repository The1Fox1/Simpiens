using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Gum.GueDeriving;
using RenderingLibrary.Graphics;
using Simpiens.Entities;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// The Tab dashboard (Unity's dashboard-root): three panels over the whole map under the header, opaque, so the map
    /// takes no clicks while they show.
    /// <list type="bullet">
    /// <item><description>The facility's sectors, each with its crawler count or UNCHARTED (260 px).</description></item>
    /// <item><description>The selected room: name, description, residents and recent events (the rest of the width).</description></item>
    /// <item><description>The selected crawler's dossier (380 px).</description></item>
    /// </list>
    /// </summary>
    public sealed class DashboardPanels
    {
        /// <summary>The columns' widths; the dossier's is with a 2x portrait, and a larger portrait widens it by as much.</summary>
        public const float SectorsWidth = 260f, DossierWidth = 380f, Outer = 12f, Margin = 4f, Inner = 14f;


        private readonly DashboardModel _model;
        private readonly GraphicalUiElement _sectorsList;
        private readonly ContainerRuntime _dossierDetails;
        private readonly GraphicalUiElement _residentsList, _eventsList, _affinitiesList;
        private readonly TextRuntime _sectorTitle, _sectorDescription, _residentsEmpty, _eventsEmpty, _dossierEmpty, _dossierName, _dossierBadge, _goal, _action, _affinitiesEmpty;
        private readonly TextRuntime _groups, _recruitText; // Epic 10 G4
        private readonly TextRuntime _held, _asks; // Epic 11, S2.5: a skill the budget holds; an asking wage above the wage
        private readonly TextRuntime _techniques; // Epic 11, S4.9: the techniques it holds, their words in the line's tip
        private readonly SpriteRuntime _portraitBadge; // Epic 11, S5.8: a guild member's role at its portrait's corner
        private readonly ContainerRuntime _techniquesLine;
        private string _techniquesTip;
        private readonly TextRuntime _legend; // Epic 11, S6.6: its epithet, earned traits and scars, their words in the line's tip
        private readonly ContainerRuntime _legendLine;
        private readonly ContainerRuntime _gearLine; // its tip: the masterpieces' stories (Epic 11, S8.5)
        private string _gearTip;
        private string _legendTip;
        private readonly GraphicalUiElement _affinitiesViewer;
        private const float PlaytestRowHeight = 24f, PlaytestLabelWidth = 62f; // the playtest tools' row under the sway, and its label
        private readonly SkillLine _skills; // Epic 10 Part 3, K9.5; with passions' flames since Epic 11, S1.6
        private readonly TextRuntime _description, _moodLine; // Epic UI-Beta B3

        // The dossier's tabs (Epic LIFE-1, L1.7, D10; Epic UI-6, UI6-1): Crawler, Mind, Today and Bonds
        private readonly ContainerRuntime _crawlerTab, _mindTab, _todayTab, _bondsTab;
        private readonly TextRuntime _mindMood, _mindTaste, _mindKeepsakes, _mindAspiration, _mindPetitionText, _mindWhy, _todayEmpty;
        private readonly ContainerRuntime _mindPetitionRow;
        private string _mindPetitionTip;
        private readonly GraphicalUiElement _mindList, _mindDecisionList, _todayList;
        private readonly List<TextRuntime> _mindRows = new List<TextRuntime>(24), _mindDecisionRows = new List<TextRuntime>(4), _todayRows = new List<TextRuntime>(32);
        private int _tab;

        /// <summary>The Mind, Today and Bonds tabs' lists: at 720 rows they end inside the frame.</summary>
        public const float MindListHeight = 64f, TodayListHeight = 306f, BondsListHeight = 300f;
        private const float TabHeight = 18f;
        private readonly PortraitAtlas _portraits;
        private readonly ContainerRuntime _detail, _dossier, _who;
        private readonly GraphicalUiElement _residentsScroll;
        private Rectangle _portraitShown;
        private int _portraitSize, _residentFaceSize;

        /// <summary>The residents' list's height with 1x faces, and a resident's card's (Unity's max-height and row).</summary>
        private const float ResidentsHeight = 240f, ResidentHeight = 46f, ResidentSpacing = 6f;
        private readonly RectangleRuntime _dossierBadgeFill;
        private readonly List<Card> _sectorCards = new List<Card>(16), _residentCards = new List<Card>(16);
        private readonly List<BuildingCard> _buildingCards = new List<BuildingCard>(16);
        private readonly Button[] _chronicleFilters = new Button[ChronicleCategories.Filters.Length];
        private readonly List<(TextRuntime Text, RectangleRuntime Stripe)> _eventRows = new List<(TextRuntime, RectangleRuntime)>(SectorPanelModel.MaxEvents);
        private readonly List<TextRuntime> _affinityRows = new List<TextRuntime>(16);
        private readonly List<(ContainerRuntime Row, ContainerRuntime FaceBox, SpriteRuntime Face)> _affinityFaces = new List<(ContainerRuntime, ContainerRuntime, SpriteRuntime)>(16);
        private readonly List<string> _affinityTips = new List<string>(16);
        private readonly DriveBar _health, _hunger, _energy, _social, _frustration;

        public DashboardPanels(DashboardModel model, IconAtlas icons, PortraitAtlas portraits = null, bool playtest = false)
        {
            _icons = icons;
            _portraits = portraits;
            _model = model;
            Root = new ContainerRuntime
            {
                Name = "dashboard-root",
                WidthUnits = DimensionUnitType.RelativeToParent,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = -HeaderBar.Height,
                Y = HeaderBar.Height,
                HasEvents = true,
            };
            UiParts.AddFill(Root, UiStyle.Backdrop);

            // Column 1: the facility's sectors and their buildings (Epic PLACES plan 4, W.2, D10)
            var sectors = Panel(Outer + Margin, SectorsWidth, "THE FLOOR", out var sectorsBody);
            LegendsButton = UiParts.Button("Legends", 76f, 20f, UiText.SmallBold);
            LegendsButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            LegendsButton.Visual.XOrigin = HorizontalAlignment.Right;
            LegendsButton.Visual.X = -Inner;
            LegendsButton.Visual.Y = 10f;
            LegendsButton.Click += (_, _) => _model.RequestHallOfLegends();
            sectors.Children.Add(LegendsButton.Visual);
            sectorsBody.HeightUnits = DimensionUnitType.RelativeToParent;
            sectorsBody.Height = -2f * Inner;
            sectors.Children.Add(sectorsBody);
            _sectorsList = Scroll(sectorsBody, 0f, 4f, fill: true);
            Root.Children.Add(sectors);

            // Column 2: the selected sector
            float detailX = Outer + Margin + SectorsWidth + 2f * Margin;
            var detail = Panel(detailX, 0f, null, out var detailBody);
            _detail = detail;
            detail.WidthUnits = DimensionUnitType.RelativeToParent;
            detailBody.HeightUnits = DimensionUnitType.RelativeToParent; // the events fill what is left (Unity's flex-grow)
            detailBody.Height = -2f * Inner;
            _sectorTitle = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.Title);
            detailBody.Children.Add(_sectorTitle);
            _sectorDescription = Wrapped(string.Empty, UiStyle.TextSecondary, UiText.Body);
            var description = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 36f }; // two lines
            description.Children.Add(_sectorDescription);
            detailBody.Children.Add(description);
            detailBody.Children.Add(Window.Gap(8f));
            detailBody.Children.Add(Window.SubHeader("WHO IS HERE"));
            _residentsEmpty = UiParts.Text("No residents in this sector.", UiStyle.TextMuted, UiText.Small);
            detailBody.Children.Add(_residentsEmpty);
            _residentsList = Scroll(detailBody, ResidentsHeight, ResidentSpacing, out _residentsScroll); // Unity's max-height
            detailBody.Children.Add(Window.Gap(8f));
            detailBody.Children.Add(Window.SubHeader("WHAT HAPPENED HERE"));
            var filterRow = new ContainerRuntime
            {
                ChildrenLayout = ChildrenLayout.LeftToRightStack,
                StackSpacing = 4f,
                WidthUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 24f,
            };
            for (int i = 0; i < ChronicleCategories.Filters.Length; i++)
            {
                var filter = ChronicleCategories.Filters[i];
                var button = UiParts.Button(ChronicleCategories.Label(filter), FilterWidth(filter), 22f, UiText.SmallBold);
                button.Click += (_, _) => { _model.SetChronicleFilter(filter); Bind(); };
                _chronicleFilters[i] = button;
                filterRow.Children.Add(button.Visual);
            }
            detailBody.Children.Add(filterRow);
            _eventsEmpty = UiParts.Text("Nothing has happened here yet.", UiStyle.TextMuted, UiText.Small);
            detailBody.Children.Add(_eventsEmpty);
            _eventsList = Scroll(detailBody, 0f, 4f, fill: true);
            detail.Children.Add(detailBody);
            Root.Children.Add(detail);

            // Column 3: the dossier
            var dossier = Panel(0f, DossierWidth, "THE CRAWLER", out var dossierBody);
            _dossier = dossier;
            dossier.XUnits = GeneralUnitType.PixelsFromLarge;
            dossier.XOrigin = HorizontalAlignment.Right;
            dossier.X = -(Outer + Margin);
            _dossierEmpty = Wrapped(DossierModel.EmptyText, UiStyle.TextMuted, UiText.Body);
            dossierBody.Children.Add(Window.Gap(20f));
            dossierBody.Children.Add(_dossierEmpty);
            _dossierDetails = UiParts.Column(4f);
            _dossierDetails.WidthUnits = DimensionUnitType.RelativeToParent;
            _dossierDetails.Width = 0f;
            // The header (Epic UI-Beta B3, D8): the portrait at the atlas's scale, beside it the name, who it is, the state and how it feels
            var header = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToChildren, Height = 0f };
            Portrait = new SpriteRuntime
            {
                Texture = portraits?.Texture,
                TextureAddress = TextureAddress.Custom,
                WidthUnits = DimensionUnitType.Absolute,
                HeightUnits = DimensionUnitType.Absolute,
                Visible = false,
            };
            header.Children.Add(Portrait);
            // A guild member's role badge at the portrait's top right (Epic 11, S5.8, D24)
            _portraitBadge = UiParts.Glyph(Simpiens.Presentation.Art.UiKit.RoleFront, UiStyle.Accent);
            _portraitBadge.Visible = false;
            header.Children.Add(_portraitBadge);
            var who = UiParts.Column(4f);
            _who = who;
            who.WidthUnits = DimensionUnitType.RelativeToParent;
            _dossierName = Wrapped(string.Empty, UiStyle.TextTitle, UiText.Title);
            who.Children.Add(_dossierName);
            _description = Wrapped(string.Empty, UiStyle.TextSecondary, UiText.Small);
            who.Children.Add(_description);
            // The state's badge, and beside it the dossier's tabs (Epic LIFE-1, L1.7, D10): on the badge's line, so they cost the
            // dossier no height at 720 rows (F4)
            var badgeRow = new ContainerRuntime { ChildrenLayout = ChildrenLayout.LeftToRightStack, StackSpacing = 4f, WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToChildren, Height = 0f };
            var badge = Badge(out _dossierBadge, out _dossierBadgeFill);
            badge.YUnits = GeneralUnitType.PixelsFromSmall; // in the stack, not centred
            badge.YOrigin = VerticalAlignment.Top;
            badge.Y = 0f;
            badgeRow.Children.Add(badge);
            FollowButton = UiParts.Button("Follow", 68f, 20f, UiText.SmallBold);
            FollowButton.Visual.YUnits = GeneralUnitType.PixelsFromSmall;
            FollowButton.Visual.YOrigin = VerticalAlignment.Top;
            FollowButton.Visual.Y = 0f;
            FollowButton.Click += (_, _) => { _model.ToggleFollow(); Bind(); };
            badgeRow.Children.Add(FollowButton.Visual);
            who.Children.Add(badgeRow);
            _moodLine = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            who.Children.Add(_moodLine);
            header.Children.Add(who);
            _dossierDetails.Children.Add(header);
            // The dossier's four tabs (Epic LIFE-1, L1.7; Epic UI-6, UI6-1): Crawler, Mind, Today and Bonds
            var tabRow = new ContainerRuntime { ChildrenLayout = ChildrenLayout.LeftToRightStack, StackSpacing = 4f, WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToChildren, Height = 0f };
            CrawlerTabButton = TabButton("Crawler", 64f, 0);
            MindTabButton = TabButton("Mind", 50f, 1);
            TodayTabButton = TabButton("Today", 54f, 2);
            BondsTabButton = TabButton("Bonds", 54f, 3);
            tabRow.Children.Add(CrawlerTabButton.Visual);
            tabRow.Children.Add(MindTabButton.Visual);
            tabRow.Children.Add(TodayTabButton.Visual);
            tabRow.Children.Add(BondsTabButton.Visual);
            _dossierDetails.Children.Add(tabRow);
            // The Crawler tab: everything the dossier showed before its tabs
            _crawlerTab = UiParts.Column(4f);
            _crawlerTab.WidthUnits = DimensionUnitType.RelativeToParent;
            _crawlerTab.Width = 0f;
            // No gap under the header, and none of their own before the sections below (the column's spacing breaks them): the
            // skills' line took those 18 pixels, and at 720 rows the dossier has none to spare (Epic 10 Part 3, K9.5)
            _crawlerTab.Children.Add(Window.SubHeader("NEEDS"));
            _health = new DriveBar(_crawlerTab, "Health:", UiStyle.DriveHealth);
            _hunger = new DriveBar(_crawlerTab, "Hunger:", UiStyle.DriveHunger);
            _energy = new DriveBar(_crawlerTab, "Energy:", UiStyle.DriveEnergy);
            _social = new DriveBar(_crawlerTab, "Social:", UiStyle.DriveSocial);
            _frustration = new DriveBar(_crawlerTab, "Frustration:", UiStyle.Danger);
            // What it wears (Epic 10 G3's gear, W1.6b's tool; every slot from the table since Epic 10 Part 3, K1.5): each piece's
            // icon at 1x (graphics V4) and its words, on one line: the dossier has no height to spare at 720 rows
            var gearLine = _gearLine = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = IconAtlas.SmallSize, HasEvents = true };
            Equipment = new WornLine(icons);
            gearLine.Children.Add(Equipment.Visual);
            _crawlerTab.Children.Add(gearLine);
            // Its skills, the best first (Epic 10 Part 3, K9.5): one line, as the gear's, a flame on each skill it loves (Epic 11, S1.6)
            var skillLine = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToChildren, Height = 0f };
            _skills = new SkillLine();
            skillLine.Children.Add(_skills.Visual);
            _crawlerTab.Children.Add(skillLine);
            // Who taught it (Epic 11, S3.5: "Mining taught by Bram"), then a skill the mastery budget holds (S2.5, D7: "Foraging
            // held at 5: two crafts past Apprentice"). Shown only when there is either, taking its line from the feelings' list,
            // so the dossier keeps its height at 720 rows
            // The techniques it holds (Epic 11, S4.9, D18): "Shield Wall · Seam Student", what each does in the line's tip. Shown
            // only when it holds any, taking its line from the feelings' list as the held line does
            _techniquesLine = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToChildren, Height = 0f, HasEvents = true, Visible = false };
            _techniquesLine.Click += (_, _) => { if (_model.Dossier.HasCrawler && !_model.Dossier.IsDead) OpenTechniques?.Invoke(_model.Dossier.CrawlerId); }; // anyone's tree (S4.11, D25)
            _techniques = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _techniquesLine.Children.Add(_techniques);
            _crawlerTab.Children.Add(_techniquesLine);
            // Its legend (Epic 11, S6.6, D36): "Beetlebane, 3 creatures slain · Battle-Hardened · a scar", what each is in the tip;
            // shown only when it has any, its line from the feelings' list as the techniques' is
            _legendLine = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToChildren, Height = 0f, HasEvents = true, Visible = false };
            _legend = UiParts.Text(string.Empty, UiStyle.Accent, UiText.Small);
            _legendLine.Children.Add(_legend);
            _crawlerTab.Children.Add(_legendLine);
            _held = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
            _held.Visible = false;
            _crawlerTab.Children.Add(_held);
            // Its groups (Epic 10 G4): "Settlement: led by Mara · Guild: member, 5g a visit", and in amber what it asks above
            // that wage (Epic 11, S2.5, D8): "asks 7g"
            var groupsLine = UiParts.Row(6f);
            groupsLine.YUnits = GeneralUnitType.PixelsFromSmall; // in the stack, not centred
            groupsLine.YOrigin = VerticalAlignment.Top;
            groupsLine.Y = 0f;
            _groups = UiParts.Text(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _asks = UiParts.Text(string.Empty, UiStyle.Warning, UiText.Small);
            _asks.Visible = false;
            groupsLine.Children.Add(_groups);
            groupsLine.Children.Add(_asks);
            _crawlerTab.Children.Add(groupsLine);
            _crawlerTab.Children.Add(Window.Gap(0f));
            _crawlerTab.Children.Add(Window.SubHeader("WHAT THEY'RE DOING"));
            var intent = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 44f };
            UiParts.AddInset(intent);
            _goal = IntentRow(intent, "Goal:", 6f);
            _action = IntentRow(intent, "Action:", 24f);
            _crawlerTab.Children.Add(intent);
            _crawlerTab.Children.Add(Window.Gap(0f));
            _crawlerTab.Children.Add(Window.SubHeader("YOUR SWAY"));
            // Whether it would sign on with the guild, then Recruit (Epic 10 G4, D6). Calm Frustration stood beside it until the
            // producer named it a debug action (2026-11-21): it is one of the playtest tools now
            _recruitText = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            _crawlerTab.Children.Add(_recruitText);
            // In the dossier's stack, so not UiParts.Row, which centres itself in its parent
            var actions = new ContainerRuntime
            {
                ChildrenLayout = ChildrenLayout.LeftToRightStack,
                StackSpacing = 8f,
                WidthUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 32f,
            };
            RecruitButton = UiParts.Button("Recruit", 0f, 32f, UiText.BodyBold);
            // One of the patron's people is sponsored, not recruited (Epic 11, S4.9, D18): the same button, by who is shown,
            // opens its technique tree (S4.11, D25)
            RecruitButton.Click += (_, _) =>
            {
                if (_model.Dossier.IsOurs) OpenTechniques?.Invoke(_model.Dossier.CrawlerId);
                else _model.Dossier.Recruit();
            };
            actions.Children.Add(RecruitButton.Visual);
            _crawlerTab.Children.Add(actions);
            // The playtest tools (ClientOptions.PlaytestTools: development builds, or --playtest), a row under the sway marked as
            // such; built only when asked for, so the dossier tests and renders see nothing of them
            if (playtest)
            {
                var tools = new ContainerRuntime
                {
                    ChildrenLayout = ChildrenLayout.LeftToRightStack,
                    StackSpacing = 8f,
                    WidthUnits = DimensionUnitType.RelativeToParent,
                    Width = 0f,
                    Height = PlaytestRowHeight,
                };
                var label = UiParts.Text("PLAYTEST", UiStyle.TextMuted, UiText.SmallBold);
                label.WidthUnits = DimensionUnitType.Absolute;
                label.Width = PlaytestLabelWidth;
                label.YUnits = GeneralUnitType.PixelsFromMiddle;
                label.YOrigin = VerticalAlignment.Center;
                label.Y = 0f;
                tools.Children.Add(label);
                CalmButton = UiParts.Button("Calm", 0f, PlaytestRowHeight, UiText.SmallBold);
                MaxTrustButton = UiParts.Button("Max Trust", 0f, PlaytestRowHeight, UiText.SmallBold);
                DownButton = UiParts.Button("Down", 0f, PlaytestRowHeight, UiText.SmallBold);
                CalmButton.Click += (_, _) => { _model.Dossier.Calm(); };
                MaxTrustButton.Click += (_, _) => { _model.Dossier.MaxStanding(); };
                DownButton.Click += (_, _) => { _model.Dossier.Down(); };
                tools.Children.Add(CalmButton.Visual);
                tools.Children.Add(MaxTrustButton.Visual);
                tools.Children.Add(DownButton.Visual);
                _crawlerTab.Children.Add(tools);
            }
            _dossierDetails.Children.Add(_crawlerTab);
            // The Mind tab (Epic LIFE-1, L1.7, D10): the mood, its reason, then its terms and thoughts, the largest first
            _mindTab = UiParts.Column(4f);
            _mindTab.WidthUnits = DimensionUnitType.RelativeToParent;
            _mindTab.Width = 0f;
            _mindTab.Visible = false;
            _mindTab.Children.Add(Window.SubHeader("MOOD"));
            _mindMood = Wrapped(string.Empty, UiStyle.TextLight, UiText.Body);
            _mindTab.Children.Add(_mindMood);
            _mindTaste = Wrapped(string.Empty, UiStyle.TextSecondary, UiText.Small);
            _mindTaste.Visible = false;
            _mindTab.Children.Add(_mindTaste);
            _mindKeepsakes = Wrapped(string.Empty, UiStyle.TextLight, UiText.Small);
            _mindKeepsakes.Visible = false;
            _mindTab.Children.Add(_mindKeepsakes);
            _mindAspiration = Wrapped(string.Empty, UiStyle.Accent, UiText.Small);
            _mindAspiration.Visible = false;
            _mindTab.Children.Add(_mindAspiration);
            _mindPetitionRow = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.RelativeToParent,
                Width = 0f,
                Height = 22f,
                Visible = false,
                HasEvents = true,
            };
            _mindPetitionText = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            UiParts.CentreVertically(_mindPetitionText);
            _mindPetitionRow.Children.Add(_mindPetitionText);
            DeclinePetitionButton = UiParts.Button("Decline", 60f, 22f, UiText.SmallBold);
            DeclinePetitionButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            DeclinePetitionButton.Visual.XOrigin = HorizontalAlignment.Right;
            DeclinePetitionButton.Visual.X = 0f;
            DeclinePetitionButton.Click += (_, _) => _model.Dossier.AnswerPetition(grant: false);
            GrantPetitionButton = UiParts.PrimaryButton("Grant", 54f, 22f, UiText.SmallBold);
            GrantPetitionButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            GrantPetitionButton.Visual.XOrigin = HorizontalAlignment.Right;
            GrantPetitionButton.Visual.X = -66f;
            GrantPetitionButton.Click += (_, _) => _model.Dossier.AnswerPetition(grant: true);
            _mindPetitionRow.Children.Add(GrantPetitionButton.Visual);
            _mindPetitionRow.Children.Add(DeclinePetitionButton.Visual);
            _mindTab.Children.Add(_mindPetitionRow);
            _mindTab.Children.Add(Window.SubHeader("WHY THIS GOAL"));
            _mindWhy = Wrapped(string.Empty, UiStyle.Accent, UiText.Small);
            _mindTab.Children.Add(_mindWhy);
            _mindDecisionList = Scroll(_mindTab, 50f, 2f);
            _mindTab.Children.Add(Window.SubHeader("WHAT WEIGHS ON THEM"));
            _mindList = Scroll(_mindTab, MindListHeight, 2f);
            _dossierDetails.Children.Add(_mindTab);
            // The Today tab: its day since midnight, newest first
            _todayTab = UiParts.Column(4f);
            _todayTab.WidthUnits = DimensionUnitType.RelativeToParent;
            _todayTab.Width = 0f;
            _todayTab.Visible = false;
            _todayTab.Children.Add(Window.SubHeader("TODAY"));
            _todayEmpty = UiParts.Text(DayLogModel.EmptyText, UiStyle.TextMuted, UiText.Small);
            _todayTab.Children.Add(_todayEmpty);
            _todayList = Scroll(_todayTab, TodayListHeight, 2f);
            _dossierDetails.Children.Add(_todayTab);
            // The Bonds tab (Epic UI-6, UI6-1): feelings and relationships at full list height
            _bondsTab = UiParts.Column(4f);
            _bondsTab.WidthUnits = DimensionUnitType.RelativeToParent;
            _bondsTab.Width = 0f;
            _bondsTab.Visible = false;
            _bondsTab.Children.Add(Window.SubHeader("FEELINGS (WARMTH / TRUST / FEAR / RESPECT)"));
            _affinitiesEmpty = UiParts.Text("No relationships yet.", UiStyle.TextMuted, UiText.Small);
            _bondsTab.Children.Add(_affinitiesEmpty);
            _affinitiesList = Scroll(_bondsTab, BondsListHeight, 2f, out _affinitiesViewer);
            _dossierDetails.Children.Add(_bondsTab);
            ShowTab(0);
            dossierBody.Children.Add(_dossierDetails);
            dossier.Children.Add(dossierBody);
            Root.Children.Add(dossier);
            Fit(portraits?.Size ?? PortraitAtlas.FramedSize * PortraitAtlas.BaseScale);
            FitFaces(portraits?.ScaledFaceSize ?? PortraitAtlas.FaceSize);
        }

        /// <summary>
        /// Lays who is in the sector out for faces <paramref name="size"/> pixels square (the producer, 2026-11-03: 1x
        /// faces were too small to make out in a large window): the cards grow to hold them, and the list with them, so it
        /// shows as many cards as before.
        /// </summary>
        public void FitFaces(int size)
        {
            if (size == _residentFaceSize) return;
            _residentFaceSize = size;
            for (int i = 0; i < _residentCards.Count; i++) _residentCards[i].FitFace(size);
            float card = Card.HeightFor(ResidentHeight, size);
            _residentsScroll.Height = (float)System.Math.Round(ResidentsHeight * (card + ResidentSpacing) / (ResidentHeight + ResidentSpacing));
        }

        /// <summary>
        /// Lays the dossier out for a portrait <paramref name="size"/> pixels square: the column widens by as much as the
        /// portrait grew, the words beside it move over, and the middle column gives up the room.
        /// </summary>
        public void Fit(int size)
        {
            if (size == _portraitSize) return;
            _portraitSize = size;
            Portrait.Width = size;
            Portrait.Height = size;
            float dossier = DossierWidth + size - PortraitAtlas.FramedSize * PortraitAtlas.BaseScale;
            _dossier.Width = dossier;
            _detail.Width = -(2f * Outer + 6f * Margin + SectorsWidth + dossier);
            float words = _portraits != null ? size + 10f : 0f;
            _who.X = words;
            _who.Width = -words;
            float full = dossier - 2f * Inner;
            RecruitButton.Width = full;
            if (MaxTrustButton != null)
            {
                float third = (float)System.Math.Floor((full - PlaytestLabelWidth - 3f * 8f) / 3f);
                CalmButton.Width = third;
                MaxTrustButton.Width = third;
                DownButton.Width = third;
            }
        }

        public ContainerRuntime Root { get; }
        /// <summary>
        /// The playtest tools (development builds, or --playtest): its frustration calmed; its warmth and trust toward the player at
        /// their most; downed where it stands. Null without them.
        /// </summary>
        public Button CalmButton { get; }
        public Button MaxTrustButton { get; }
        public Button DownButton { get; }
        private bool _playtestTipped;
        public Button RecruitButton { get; }
        public Button FollowButton { get; }

        /// <summary>Compact button in the floor panel header opening the Hall of Legends (Epic 12, D3.3).</summary>
        public Button LegendsButton { get; }

        /// <summary>The dossier's tabs (Epic LIFE-1, L1.7; Epic UI-6, UI6-1): Crawler, Mind, Today and Bonds; the open one is lit.</summary>
        public Button CrawlerTabButton { get; }
        public Button MindTabButton { get; }
        public Button TodayTabButton { get; }
        public Button BondsTabButton { get; }

        /// <summary>The open tab: 0 Crawler, 1 Mind, 2 Today, 3 Bonds.</summary>
        public int TabShown => _tab;

        /// <summary>The Mind tab's mood line as shown.</summary>
        public string MindMoodShown => _mindMood.Text;

        /// <summary>The Mind tab's personal tastes line as shown (Epic LIFE-2, L5.6); empty when hidden.</summary>
        public string MindTasteShown => _mindTaste.Visible ? _mindTaste.Text : string.Empty;

        /// <summary>The Mind tab's keepsakes line as shown (Epic LIFE-2, L5.6); empty when hidden.</summary>
        public string MindKeepsakesShown => _mindKeepsakes.Visible ? _mindKeepsakes.Text : string.Empty;

        /// <summary>The Mind tab's aspiration line as shown (Epic LIFE-3, L7.4); empty when hidden.</summary>
        public string MindAspirationShown => _mindAspiration.Visible ? _mindAspiration.Text : string.Empty;

        /// <summary>The Mind tab's open petition line as shown (Epic LIFE-3, L7.4); empty when hidden.</summary>
        public string MindPetitionShown => _mindPetitionRow.Visible ? _mindPetitionText.Text : string.Empty;

        public Button GrantPetitionButton { get; }
        public Button DeclinePetitionButton { get; }

        /// <summary>The Mind tab's "Why this goal" headline as shown (Epic UI-6, UI6-2).</summary>
        public string MindWhyShown => _mindWhy.Text;

        /// <summary>The Mind tab's ranked decision lines as shown.</summary>
        public IEnumerable<string> MindDecisionLinesShown { get { for (int i = 0; i < _mindDecisionRows.Count; i++) if (_mindDecisionRows[i].Visible) yield return _mindDecisionRows[i].Text; } }

        /// <summary>The Mind tab's lines as shown.</summary>
        public IEnumerable<string> MindLinesShown { get { for (int i = 0; i < _mindRows.Count; i++) if (_mindRows[i].Visible) yield return _mindRows[i].Text; } }

        /// <summary>The Today tab's lines as shown, newest first.</summary>
        public IEnumerable<string> TodayLinesShown { get { for (int i = 0; i < _todayRows.Count; i++) if (_todayRows[i].Visible) yield return _todayRows[i].Text; } }

        /// <summary>The Today tab's list, for the fit test.</summary>
        public GraphicalUiElement TodayList => _todayList.Parent as GraphicalUiElement ?? _todayList;

        /// <summary>The Mind tab's list, for the fit test.</summary>
        public GraphicalUiElement MindList => _mindList.Parent as GraphicalUiElement ?? _mindList;

        /// <summary>The Bonds tab's list, for the fit test.</summary>
        public GraphicalUiElement BondsList => _affinitiesList.Parent as GraphicalUiElement ?? _affinitiesList;

        private Button TabButton(string text, float width, int tab)
        {
            var button = UiParts.Button(text, width, TabHeight, UiText.Badge);
            button.Click += (_, _) => ShowTab(tab);
            return button;
        }

        /// <summary>Opens tab <paramref name="tab"/> (0 Crawler, 1 Mind, 2 Today, 3 Bonds): only it shows, and its button is lit.</summary>
        public void ShowTab(int tab)
        {
            _tab = tab < 0 || tab > 3 ? 0 : tab;
            _crawlerTab.Visible = _tab == 0;
            _mindTab.Visible = _tab == 1;
            _todayTab.Visible = _tab == 2;
            _bondsTab.Visible = _tab == 3;
            StoneSkin.SetActive(CrawlerTabButton, _tab == 0);
            StoneSkin.SetActive(MindTabButton, _tab == 1);
            StoneSkin.SetActive(TodayTabButton, _tab == 2);
            StoneSkin.SetActive(BondsTabButton, _tab == 3);
        }

        // A tab's lines, each a wrapped row from the pool: as many shown as there are lines, the rest hidden
        private static void ShowLines(GraphicalUiElement list, List<TextRuntime> rows, int count, System.Func<int, string> line, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                if (i == rows.Count)
                {
                    var row = Wrapped(string.Empty, color, UiText.Small);
                    rows.Add(row);
                    list.Children.Add(row);
                }
                UiParts.SetText(rows[i], line(i));
                if (!rows[i].Visible) rows[i].Visible = true;
            }
            for (int i = count; i < rows.Count; i++) if (rows[i].Visible) rows[i].Visible = false;
        }
        public string GroupsShown => _groups.Text;

        /// <summary>A skill the budget holds, and the asking wage above the wage, as shown (Epic 11, S2.5); empty when hidden.</summary>
        public string SkillNotesShown => _held.Visible ? _held.Text : string.Empty;

        /// <summary>Whether the portrait's role badge shows (Epic 11, S5.8).</summary>
        public bool PortraitBadgeShown => _portraitBadge.Visible;

        /// <summary>The techniques line as shown (Epic 11, S4.9); empty when hidden.</summary>
        public string TechniquesShown => _techniquesLine.Visible ? _techniques.Text : string.Empty;

        /// <summary>The element whose tip says what each technique does.</summary>
        public GraphicalUiElement TechniquesLine => _techniquesLine;

        /// <summary>The feelings' list's height as fitted (Epic 11, F16).</summary>
        public float AffinitiesShownHeight => _affinitiesViewer.Height;

        /// <summary>The legend line as shown (Epic 11, S6.6); empty when hidden.</summary>
        public string LegendShown => _legendLine.Visible ? _legend.Text : string.Empty;

        /// <summary>The element whose tip says what the epithet, each trait and each scar are.</summary>
        public GraphicalUiElement LegendLine => _legendLine;

        /// <summary>The sway's second button as shown (its words are <see cref="RecruitShown"/>): "Recruit" for a resident, "Sponsor" for one of the patron's people.</summary>
        public string SwayButtonShown => RecruitButton.Text;

        /// <summary>The play screen's tooltips (Epic UI-Beta B5), for the techniques line's tip; null in a dashboard built alone.</summary>
        public Tooltips Tips { get; set; }
        public string AsksShown => _asks.Visible ? _asks.Text : string.Empty;
        public string SkillsShown => _skills.Text;
        public string RecruitShown => _recruitText.Text;

        public bool IsShown
        {
            get => Root.Visible;
            set => Root.Visible = value;
        }

        /// <summary>The sector cards, buildings and resident cards in use, top to bottom.</summary>
        public IReadOnlyList<Card> SectorCards => _sectorCards;
        public IReadOnlyList<BuildingCard> BuildingCards => _buildingCards;
        public Action<int> FindBuildingOnMap { get; set; }
        public Action<int> OpenBuilding { get; set; }
        public IReadOnlyList<Card> ResidentCards => _residentCards;
        public int ResidentsShown { get; private set; }
        public int EventsShown { get; private set; }
        public string SectorTitle => _sectorTitle.Text;
        public string DossierName => _dossierName.Text;
        public bool DossierShown => _dossierDetails.Visible;
        public float HungerShown => _hunger.Value;
        public float HealthShown => _health.Value;
        /// <summary>The dossier's line of what the crawler wears, slot by slot (Epic 10 Part 3, K1.5).</summary>
        public WornLine Equipment { get; }
        public string GearShown => Equipment.Shown;

        /// <summary>A click on a face (Epic UI-Beta B4, D4): the dashboard view finds that crawler on the map.</summary>
        public Action<EntityId> FindOnMap { get; set; }

        /// <summary>Sponsor, or a click on the techniques line (Epic 11, S4.11, D25): the dashboard view opens that crawler's technique tree.</summary>
        public Action<EntityId> OpenTechniques { get; set; }

        /// <summary>The recent events' rows, in order (tests click them).</summary>
        public GraphicalUiElement EventRowBox(int index) => (GraphicalUiElement)_eventRows[index].Text.Parent;

        /// <summary>Chronicle category filter buttons (Epic UI-6, UI6-2).</summary>
        public Button ChronicleFilterButton(ChronicleFilter filter) => _chronicleFilters[(int)filter];
        public ChronicleFilter ChronicleFilterShown => _model.Sectors.Filter;
        public Color EventStripeColor(int index) => _eventRows[index].Stripe.FillColor;

        /// <summary>The faces on the residents' cards and the affinities' rows, in order (tests click them).</summary>
        public ContainerRuntime ResidentFace(int index) => _residentCards[index].FaceBox;
        public ContainerRuntime AffinityFace(int index) => _affinityFaces[index].FaceBox;

        /// <summary>The selected crawler's portrait at 2x (Epic UI-Beta B3); hidden for one with no look, or with no atlas.</summary>
        public SpriteRuntime Portrait { get; }

        /// <summary>The header's words: "Human, average build. Resident." and "Content. Health 100%."</summary>
        public string DescriptionShown => _description.Text;
        public string MoodShown => _moodLine.Text;

        private readonly IconAtlas _icons;

        public void Bind()
        {
            IsShown = _model.PanelsVisible;
            if (!IsShown) return;
            var panel = _model.Sectors;

            // Sectors and each zone's buildings (Epic PLACES plan 4, W.2, D10)
            var rows = panel.Sectors;
            var buildings = panel.Buildings;
            while (_sectorCards.Count < rows.Count)
            {
                var card = new Card(38f);
                card.Root.Click += (_, _) => { if (card.SectorId >= 0) _model.SelectSector(card.SectorId); Bind(); };
                _sectorCards.Add(card);
            }
            while (_buildingCards.Count < buildings.Count)
            {
                var card = new BuildingCard();
                card.Root.Click += (_, _) => { if (card.BuildingIndex >= 0) FindBuildingOnMap?.Invoke(card.BuildingIndex); };
                card.OpenButton.Click += (_, _) => { if (card.BuildingIndex >= 0) OpenBuilding?.Invoke(card.BuildingIndex); };
                _buildingCards.Add(card);
            }
            if (FloorLayoutChanged(rows, buildings))
            {
                _sectorsList.Children.Clear();
                int b = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    _sectorsList.Children.Add(_sectorCards[i].Root);
                    while (b < buildings.Count && buildings[b].SectorId == rows[i].SectorId)
                    {
                        _sectorsList.Children.Add(_buildingCards[b].Root);
                        b++;
                    }
                }
            }
            for (int i = 0; i < _sectorCards.Count; i++)
            {
                var card = _sectorCards[i];
                card.Root.Visible = i < rows.Count;
                if (i >= rows.Count) continue;
                var row = rows[i];
                card.SectorId = row.SectorId;
                UiParts.SetText(card.Name, row.Name);
                card.Name.Color = row.Shrouded ? UiStyle.TextSecondary : UiStyle.TextBright;
                UiParts.SetText(card.Badge, row.Badge);
                card.Badge.Color = row.Shrouded ? UiStyle.TextSecondary : UiStyle.Accent;
                card.BadgeFill.FillColor = row.Shrouded ? UiParts.Alpha(UiStyle.TextMuted, 0.25f) : UiStyle.Inset;
                card.Style(row.Selected ? UiStyle.Border : row.Shrouded ? UiStyle.Shrouded : UiStyle.Card, row.Selected ? UiStyle.Accent : row.Shrouded ? UiStyle.ShroudedBorder : UiStyle.CardBorder, row.Selected);
            }
            for (int i = 0; i < _buildingCards.Count; i++)
            {
                var card = _buildingCards[i];
                card.Root.Visible = i < buildings.Count;
                if (i >= buildings.Count) continue;
                var brow = buildings[i];
                card.Bind(brow);
            }

            // The selected sector
            UiParts.SetText(_sectorTitle, panel.Title);
            UiParts.SetText(_sectorDescription, panel.Description);
            var residents = panel.Residents;
            while (_residentCards.Count < residents.Count)
            {
                var card = new Card(ResidentHeight, withDetail: true, faces: _portraits);
                card.FitFace(_residentFaceSize);
                if (card.FaceBox != null) card.FaceBox.Click += (_, _) => { if (card.CrawlerId != default) FindOnMap?.Invoke(card.CrawlerId); };
                card.Root.Click += (_, _) => { if (card.CrawlerId != default) _model.SelectCrawler(card.CrawlerId); Bind(); };
                _residentCards.Add(card);
                _residentsList.Children.Add(card.Root);
            }
            for (int i = 0; i < _residentCards.Count; i++)
            {
                var card = _residentCards[i];
                card.Root.Visible = i < residents.Count;
                if (i >= residents.Count) continue;
                var row = residents[i];
                card.CrawlerId = row.CrawlerId;
                if (card.FaceBox != null) UiParts.SetFace(card.FaceBox, card.Face, _portraits, row.HasPortrait, row.Portrait, scaled: true);
                UiParts.SetText(card.Name, row.Name);
                UiParts.SetText(card.Detail, row.Activity);
                UiParts.SetText(card.Badge, row.Badge);
                card.Badge.Color = UiStyle.BadgeText;
                card.BadgeFill.FillColor = UiStyle.StateColor(row.State);
                card.Style(row.Selected ? UiStyle.Border : UiStyle.Card, row.Selected ? UiStyle.Success : UiStyle.CardBorder, row.Selected, UiStyle.Success);
            }
            ResidentsShown = residents.Count;
            _residentsEmpty.Visible = residents.Count == 0;

            for (int i = 0; i < _chronicleFilters.Length; i++)
                StoneSkin.SetActive(_chronicleFilters[i], ChronicleCategories.Filters[i] == panel.Filter);

            var events = panel.Events;
            var tiers = panel.EventTiers;
            for (int i = 0; i < events.Count; i++)
            {
                if (i == _eventRows.Count) _eventRows.Add(EventRow());
                UiParts.SetText(_eventRows[i].Text, events[i]);
                _eventRows[i].Stripe.FillColor = i < tiers.Count ? TierColor(tiers[i]) : UiStyle.Stock;
                ((GraphicalUiElement)_eventRows[i].Text.Parent).Visible = true;
            }
            for (int i = events.Count; i < _eventRows.Count; i++) ((GraphicalUiElement)_eventRows[i].Text.Parent).Visible = false;
            EventsShown = events.Count;
            _eventsEmpty.Visible = events.Count == 0;
            if (events.Count == 0)
                UiParts.SetText(_eventsEmpty, panel.HasUnfilteredEvents ? "No events match this filter." : "Nothing has happened here yet.");

            // The dossier
            var dossier = _model.Dossier;
            _dossierEmpty.Visible = !dossier.HasCrawler;
            _dossierDetails.Visible = dossier.HasCrawler;
            if (!dossier.HasCrawler) return;
            UiParts.SetText(_dossierName, dossier.Name);
            UiParts.SetText(_description, dossier.Description);
            UiParts.SetText(_moodLine, dossier.IntentionLine.Length > 0 ? dossier.MoodLine + " " + dossier.IntentionLine : dossier.MoodLine); // the day's intention on the mood's line, no row of its own (plan 3's V.1)
            bool portrait = dossier.HasPortrait && _portraits != null;
            if (Portrait.Visible != portrait) Portrait.Visible = portrait;
            if (portrait)
            {
                var source = _portraits.Show(dossier.Portrait);
                if (source != _portraitShown) Portrait.SourceRectangle = _portraitShown = source;
            }
            string roleGlyph = portrait ? CallingTexts.Glyph(dossier.Role) : null;
            if (roleGlyph != null)
            {
                UiParts.SetGlyph(_portraitBadge, roleGlyph);
                _portraitBadge.X = Portrait.Width - _portraitBadge.Width - 3f;
                _portraitBadge.Y = 3f;
            }
            else if (_portraitBadge.Visible) _portraitBadge.Visible = false;
            UiParts.SetText(_dossierBadge, dossier.Badge);
            _dossierBadgeFill.FillColor = UiStyle.StateColor(dossier.State);
            bool canFollow = dossier.CanFollow;
            if (FollowButton.Visual.Visible != canFollow) FollowButton.Visual.Visible = canFollow;
            if (canFollow)
            {
                if (!string.Equals(FollowButton.Text, dossier.FollowText, System.StringComparison.Ordinal))
                    FollowButton.Text = dossier.FollowText;
                StoneSkin.SetActive(FollowButton, dossier.IsFollowing);
            }
            if (_tab == 1)
            {
                var mind = dossier.Mind;
                UiParts.SetText(_mindMood, mind.Headline);
                bool hasTaste = mind.TasteLine.Length > 0;
                if (_mindTaste.Visible != hasTaste) _mindTaste.Visible = hasTaste;
                if (hasTaste) UiParts.SetText(_mindTaste, mind.TasteLine);
                bool hasKeepsakes = mind.KeepsakeLine.Length > 0;
                if (_mindKeepsakes.Visible != hasKeepsakes) _mindKeepsakes.Visible = hasKeepsakes;
                if (hasKeepsakes) UiParts.SetText(_mindKeepsakes, mind.KeepsakeLine);
                bool hasAspiration = mind.AspirationLine.Length > 0;
                if (_mindAspiration.Visible != hasAspiration) _mindAspiration.Visible = hasAspiration;
                if (hasAspiration) UiParts.SetText(_mindAspiration, mind.AspirationLine);
                bool hasPetition = mind.HasOpenPetition;
                if (_mindPetitionRow.Visible != hasPetition) _mindPetitionRow.Visible = hasPetition;
                if (hasPetition) UiParts.SetText(_mindPetitionText, mind.PetitionTitle);
                string petTip = hasPetition ? mind.PetitionLine : null;
                if (!string.Equals(_mindPetitionTip, petTip, System.StringComparison.Ordinal))
                {
                    _mindPetitionTip = petTip;
                    Tips?.Register(_mindPetitionRow, petTip);
                }
                UiParts.SetText(_mindWhy, mind.DecisionHeadline.Length > 0 ? mind.DecisionHeadline : "No recent decision recorded yet.");
                ShowLines(_mindDecisionList, _mindDecisionRows, mind.Decisions.Count, i => mind.Decisions[i].Text, UiStyle.TextLight);
                ShowLines(_mindList, _mindRows, mind.Lines.Count, i => mind.Lines[i].Text, UiStyle.TextLight);
            }
            else if (_tab == 2)
            {
                var today = dossier.Today;
                ShowLines(_todayList, _todayRows, today.Lines.Count, i => today.Lines[i].Shown, UiStyle.TextLight);
                bool empty = today.Lines.Count == 0;
                if (_todayEmpty.Visible != empty) _todayEmpty.Visible = empty;
            }
            _health.Set(dossier.Health);
            Equipment.Show(dossier.Equipment);
            if (!string.Equals(_gearTip, dossier.GearTip, System.StringComparison.Ordinal))
            {
                _gearTip = dossier.GearTip;
                Tips?.Register(_gearLine, _gearTip.Length > 0 ? _gearTip : null); // a masterpiece's story (Epic 11, S8.5, D45)
            }
            _hunger.Set(dossier.Hunger);
            _energy.Set(dossier.Energy);
            _social.Set(dossier.Social);
            _frustration.Set(dossier.Frustration);
            UiParts.SetText(_goal, dossier.Goal);
            UiParts.SetText(_action, PlaceTexts.WithDoing(dossier.Action, dossier.Place));
            // Affinities as rows (Epic UI-Beta B4): the peer's face, then its line
            var affinities = dossier.AffinityRows;
            for (int i = 0; i < affinities.Count; i++)
            {
                if (i == _affinityRows.Count)
                {
                    var row = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = PortraitAtlas.FaceSize + 2f, HasEvents = true };
                    var box = UiParts.FaceBox(_portraits, out var face);
                    UiParts.CentreVertically(box);
                    int index = _affinityRows.Count;
                    box.Click += (_, _) =>
                    {
                        var rows = _model.Dossier.AffinityRows;
                        if (index < rows.Count) FindOnMap?.Invoke(rows[index].PeerId);
                    };
                    row.Children.Add(box);
                    var text = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
                    text.X = PortraitAtlas.FaceSize + 8f;
                    UiParts.CentreVertically(text);
                    row.Children.Add(text);
                    _affinityRows.Add(text);
                    _affinityFaces.Add((row, box, face));
                    _affinityTips.Add(string.Empty);
                    _affinitiesList.Children.Add(row);
                }
                var (rowBox, faceBox, faceSprite) = _affinityFaces[i];
                UiParts.SetText(_affinityRows[i], affinities[i].Line);
                UiParts.SetFace(faceBox, faceSprite, _portraits, affinities[i].HasPortrait, affinities[i].Portrait);
                string tip = affinities[i].Tip;
                if (!string.Equals(_affinityTips[i], tip, System.StringComparison.Ordinal))
                {
                    _affinityTips[i] = tip;
                    Tips?.Register(rowBox, tip.Length > 0 ? tip : null);
                }
                rowBox.Visible = true;
            }
            for (int i = affinities.Count; i < _affinityRows.Count; i++)
            {
                _affinityFaces[i].Row.Visible = false;
                if (_affinityTips[i].Length > 0)
                {
                    _affinityTips[i] = string.Empty;
                    Tips?.Register(_affinityFaces[i].Row, null);
                }
            }
            _affinitiesEmpty.Visible = affinities.Count == 0;
            if (MaxTrustButton != null)
            {
                CalmButton.IsEnabled = dossier.CanCalm;
                MaxTrustButton.IsEnabled = dossier.CanPlaytest;
                DownButton.IsEnabled = dossier.CanDown;
                if (!_playtestTipped && Tips != null)
                {
                    _playtestTipped = true;
                    Tips.Register(CalmButton.Visual, "Playtest: their frustration calmed to nothing.");
                    Tips.Register(MaxTrustButton.Visual, "Playtest: their warmth and trust toward you at their most (100).");
                    Tips.Register(DownButton.Visual, "Playtest: downed where they stand, as by a beetle. In a lair or a hazard they bleed out unless carried out; elsewhere it counts as a downing survived, and they lie until healed.");
                }
            }
            UiParts.SetText(_groups, dossier.Groups);
            _skills.Show(dossier.SkillsShown);
            string notes = dossier.SkillNotes;
            bool held = notes.Length > 0, techniques = dossier.Techniques.Length > 0, legend = dossier.Legend.Length > 0;
            if (_held.Visible != held || _techniquesLine.Visible != techniques || _legendLine.Visible != legend)
            {
                _held.Visible = held;
                _techniquesLine.Visible = techniques;
                _legendLine.Visible = legend;
            }
            if (legend) UiParts.SetText(_legend, dossier.Legend);
            if (!string.Equals(_legendTip, dossier.LegendTip, System.StringComparison.Ordinal))
            {
                _legendTip = dossier.LegendTip;
                Tips?.Register(_legendLine, _legendTip.Length > 0 ? _legendTip : null);
            }
            if (held) UiParts.SetText(_held, notes);
            if (techniques) UiParts.SetText(_techniques, dossier.Techniques);
            if (!string.Equals(_techniquesTip, dossier.TechniquesTip, System.StringComparison.Ordinal))
            {
                _techniquesTip = dossier.TechniquesTip;
                Tips?.Register(_techniquesLine, _techniquesTip.Length > 0 ? _techniquesTip : null);
            }
            bool asks = dossier.Asks.Length > 0;
            if (_asks.Visible != asks) _asks.Visible = asks;
            if (asks) UiParts.SetText(_asks, dossier.Asks);
            bool ours = dossier.IsOurs;
            UiParts.SetText(_recruitText, ours ? dossier.SponsorText : dossier.RecruitText);
            string sway = ours ? "Sponsor" : "Recruit";
            if (!string.Equals(RecruitButton.Text, sway, System.StringComparison.Ordinal)) RecruitButton.Text = sway;
            RecruitButton.IsEnabled = ours || dossier.CanRecruit; // the tree opens for any of ours, to read it if nothing is open to sponsor
        }

        private static ContainerRuntime Panel(float x, float width, string header, out ContainerRuntime body)
        {
            var panel = new ContainerRuntime
            {
                X = x,
                Y = Outer + Margin,
                Width = width,
                HeightUnits = DimensionUnitType.RelativeToParent,
                Height = -2f * (Outer + Margin),
                ClipsChildren = true,
            };
            UiParts.AddFrame(panel);
            body = UiParts.Column(4f);
            body.X = Inner;
            body.Y = Inner;
            body.WidthUnits = DimensionUnitType.RelativeToParent;
            body.Width = -2f * Inner;
            if (header != null)
            {
                body.Children.Add(UiParts.Text(header, UiStyle.TextBright, UiText.Heading));
                body.Children.Add(Window.Gap(2f));
                body.Children.Add(Window.Rule());
                body.Children.Add(Window.Gap(6f));
            }
            return panel;
        }

        /// <summary>A scrolling list: a fixed height, or (<paramref name="fill"/>) the rest of its stack. Rows go into the returned panel.</summary>
        private static GraphicalUiElement Scroll(ContainerRuntime parent, float height, float spacing, bool fill = false)
            => Scroll(parent, height, spacing, out _, fill);

        /// <summary>A scrolling list; <paramref name="viewer"/> is the list's own box, whose height can change.</summary>
        private static GraphicalUiElement Scroll(ContainerRuntime parent, float height, float spacing, out GraphicalUiElement viewer, bool fill = false)
        {
            var scroll = new ScrollViewer();
            viewer = scroll.Visual;
            scroll.Visual.WidthUnits = DimensionUnitType.RelativeToParent;
            scroll.Width = 0f;
            scroll.Visual.HeightUnits = fill ? DimensionUnitType.Ratio : DimensionUnitType.Absolute;
            scroll.Height = fill ? 1f : height;
            var inner = scroll.InnerPanel;
            inner.ChildrenLayout = ChildrenLayout.TopToBottomStack;
            inner.StackSpacing = spacing;
            parent.Children.Add(scroll.Visual);
            return inner;
        }

        private static ContainerRuntime Stack(ContainerRuntime parent, float spacing)
        {
            var stack = UiParts.Column(spacing);
            stack.WidthUnits = DimensionUnitType.RelativeToParent;
            stack.Width = 0f;
            parent.Children.Add(stack);
            return stack;
        }

        private static TextRuntime Wrapped(string text, Color color, UiText style)
        {
            var label = UiParts.Text(text, color, style);
            label.WidthUnits = DimensionUnitType.RelativeToParent;
            label.Width = 0f;
            return label;
        }

        private (TextRuntime Text, RectangleRuntime Stripe) EventRow()
        {
            var box = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToChildren, Height = 6f, HasEvents = true };
            int index = _eventRows.Count;
            box.Click += (_, _) => // the event finds its crawler (Epic UI-Beta B5)
            {
                var actors = _model.Sectors.EventActors;
                if (index < actors.Count && actors[index] != default) FindOnMap?.Invoke(actors[index]);
            };
            UiParts.AddFill(box, UiStyle.Inset);
            var stripe = new RectangleRuntime { IsFilled = true, StrokeWidth = 0, FillColor = UiStyle.Stock, Width = 2f, HeightUnits = DimensionUnitType.RelativeToParent, Height = 0f };
            box.Children.Add(stripe);
            var text = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.Small);
            text.X = 8f;
            text.Y = 3f;
            text.WidthUnits = DimensionUnitType.RelativeToParent;
            text.Width = -16f;
            box.Children.Add(text);
            _eventsList.Children.Add(box);
            return (text, stripe);
        }

        private static float FilterWidth(ChronicleFilter filter) => filter switch
        {
            ChronicleFilter.All => 44f,
            ChronicleFilter.Milestones => 88f,
            ChronicleFilter.Combat => 68f,
            ChronicleFilter.Economy => 76f,
            ChronicleFilter.Guild => 54f,
            ChronicleFilter.Social => 58f,
            _ => 60f,
        };

        private static Color TierColor(ChronicleTier tier) => tier switch
        {
            ChronicleTier.Crisis => UiStyle.Danger,
            ChronicleTier.Notable => UiStyle.Accent,
            _ => UiStyle.Stock,
        };

        private static TextRuntime IntentRow(ContainerRuntime box, string key, float y)
        {
            var keyText = UiParts.Text(key, UiStyle.TextMuted, UiText.Small);
            keyText.X = 10f;
            keyText.Y = y;
            box.Children.Add(keyText);
            var value = UiParts.Text(string.Empty, UiStyle.Accent, UiText.BodyBold);
            value.X = 65f;
            value.Y = y - 1f;
            box.Children.Add(value);
            return value;
        }

        internal static ContainerRuntime Badge(out TextRuntime text, out RectangleRuntime fill)
        {
            var badge = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToChildren, HeightUnits = DimensionUnitType.RelativeToChildren, Width = 6f, Height = 2f };
            UiParts.CentreVertically(badge);
            fill = new RectangleRuntime { IsFilled = true, StrokeWidth = 0, WidthUnits = DimensionUnitType.RelativeToParent, HeightUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 0f };
            badge.Children.Add(fill);
            text = UiParts.Text(string.Empty, UiStyle.BadgeText, UiText.Badge);
            text.X = 6f;
            text.Y = 2f;
            badge.Children.Add(text);
            return badge;
        }

        /// <summary>A row in a list that can be clicked: a sector or a resident, with a badge on the right.</summary>
        public sealed class Card
        {
            private readonly RectangleRuntime _fill, _bar;
            private readonly RectangleRuntime _outline;
            private readonly float _height;
            private int _faceSize = PortraitAtlas.FaceSize;

            /// <summary>Words above and below on a card with a detail line, at the card's base height.</summary>
            private const float NameY = 7f, DetailY = 26f, FacePadding = 7f;

            public Card(float height, bool withDetail = false, PortraitAtlas faces = null)
            {
                _height = height;
                Root = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = height, HasEvents = true };
                _fill = new RectangleRuntime { IsFilled = true, StrokeWidth = 0, WidthUnits = DimensionUnitType.RelativeToParent, HeightUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 0f };
                _outline = new RectangleRuntime { IsFilled = false, StrokeWidth = 1, WidthUnits = DimensionUnitType.RelativeToParent, HeightUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 0f };
                _bar = new RectangleRuntime { IsFilled = true, StrokeWidth = 0, Width = 4f, HeightUnits = DimensionUnitType.RelativeToParent, Height = 0f, Visible = false };
                Root.Children.Add(_fill);
                Root.Children.Add(_outline);
                Root.Children.Add(_bar);
                Name = UiParts.Text(string.Empty, UiStyle.TextBright, UiText.BodyBold);
                Name.X = 12f;
                if (withDetail)
                {
                    Name.Y = NameY;
                    Detail = UiParts.Text(string.Empty, UiStyle.TextMuted, UiText.Small);
                    Detail.X = 12f;
                    Detail.Y = DetailY;
                    Root.Children.Add(Detail);
                }
                else
                {
                    UiParts.CentreVertically(Name);
                }
                Root.Children.Add(Name);
                if (faces != null) // a face at the left (Epic UI-Beta B4); the words move over
                {
                    FaceBox = UiParts.FaceBox(faces, out var face);
                    Face = face;
                    FaceBox.X = 12f;
                    UiParts.CentreVertically(FaceBox);
                    Root.Children.Add(FaceBox);
                    Name.X = 12f + PortraitAtlas.FaceSize + 8f;
                    if (Detail != null) Detail.X = Name.X;
                }
                var badge = Badge(out var badgeText, out var badgeFill);
                badge.XUnits = GeneralUnitType.PixelsFromLarge;
                badge.XOrigin = HorizontalAlignment.Right;
                badge.X = -10f;
                Badge = badgeText;
                BadgeFill = badgeFill;
                Root.Children.Add(badge);
            }

            /// <summary>A card's height that holds a face <paramref name="faceSize"/> pixels square: its base height, or more.</summary>
            public static float HeightFor(float height, int faceSize) => System.Math.Max(height, faceSize + 2f * FacePadding);

            /// <summary>
            /// Sizes the face <paramref name="size"/> pixels square: the card grows to hold it, the words move over and stay
            /// centred on it.
            /// </summary>
            public void FitFace(int size)
            {
                if (FaceBox == null || size == _faceSize) return;
                _faceSize = size;
                UiParts.SizeFace(FaceBox, Face, size);
                float height = HeightFor(_height, size);
                Root.Height = height;
                Name.X = 12f + size + 8f;
                if (Detail == null) return;
                Detail.X = Name.X;
                float lift = (height - _height) / 2f;
                Name.Y = NameY + lift;
                Detail.Y = DetailY + lift;
            }

            public ContainerRuntime Root { get; }

            /// <summary>The crawler's face, for a resident's card; null for a sector's. A click on it finds the crawler (<see cref="FindOnMap"/>).</summary>
            public ContainerRuntime FaceBox { get; }
            public SpriteRuntime Face { get; }
            public TextRuntime Name { get; }
            public TextRuntime Detail { get; }
            public TextRuntime Badge { get; }
            public RectangleRuntime BadgeFill { get; }
            public int SectorId { get; set; } = -1;
            public EntityId CrawlerId { get; set; }
            public bool Selected { get; private set; }

            internal void Style(Color fill, Color border, bool selected, Color? bar = null)
            {
                _fill.FillColor = fill;
                _outline.StrokeColor = border;
                _bar.Visible = selected;
                _bar.FillColor = bar ?? UiStyle.Accent;
                Selected = selected;
            }
        }

        private bool FloorLayoutChanged(IReadOnlyList<SectorRow> rows, IReadOnlyList<BuildingRow> buildings)
        {
            if (_sectorsList.Children.Count != rows.Count + buildings.Count) return true;
            for (int i = 0; i < rows.Count; i++) if (_sectorCards[i].SectorId != rows[i].SectorId) return true;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (_buildingCards[i].BuildingIndex != buildings[i].BuildingIndex || _buildingCards[i].SectorId != buildings[i].SectorId) return true;
            }
            return false;
        }

        /// <summary>A building row indented under its zone in THE FLOOR (Epic PLACES plan 4, W.2, D10).</summary>
        public sealed class BuildingCard
        {
            private const float SingleHeight = 26f, BusinessHeight = 40f;
            private readonly RectangleRuntime _fill, _outline, _bar;

            public BuildingCard()
            {
                Root = new ContainerRuntime { X = 12f, WidthUnits = DimensionUnitType.RelativeToParent, Width = -12f, Height = SingleHeight, HasEvents = true };
                _fill = new RectangleRuntime { IsFilled = true, StrokeWidth = 0, FillColor = UiStyle.Inset, WidthUnits = DimensionUnitType.RelativeToParent, HeightUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 0f };
                _outline = new RectangleRuntime { IsFilled = false, StrokeWidth = 1, StrokeColor = UiStyle.CardBorder, WidthUnits = DimensionUnitType.RelativeToParent, HeightUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 0f };
                _bar = new RectangleRuntime { IsFilled = true, StrokeWidth = 0, FillColor = UiStyle.Accent, Width = 3f, HeightUnits = DimensionUnitType.RelativeToParent, Height = 0f };
                Root.Children.Add(_fill);
                Root.Children.Add(_outline);
                Root.Children.Add(_bar);
                Name = UiParts.Text(string.Empty, UiStyle.TextLight, UiText.SmallBold);
                Name.X = 10f;
                Name.Y = 6f;
                Root.Children.Add(Name);
                Owner = UiParts.Text(string.Empty, UiStyle.Accent, UiText.Small);
                Owner.X = 10f;
                Owner.Y = 21f;
                Owner.Visible = false;
                Root.Children.Add(Owner);
                OpenButton = UiParts.Button("Open", 44f, 20f, UiText.Small);
                OpenButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
                OpenButton.Visual.XOrigin = HorizontalAlignment.Right;
                OpenButton.Visual.X = -6f;
                UiParts.CentreVertically(OpenButton.Visual);
                Root.Children.Add(OpenButton.Visual);
            }

            public ContainerRuntime Root { get; }
            public TextRuntime Name { get; }
            public TextRuntime Owner { get; }
            public Button OpenButton { get; }
            public int BuildingIndex { get; private set; } = -1;
            public int SectorId { get; private set; } = -1;

            internal void Bind(BuildingRow row)
            {
                BuildingIndex = row.BuildingIndex;
                SectorId = row.SectorId;
                UiParts.SetText(Name, row.Name);
                Name.Color = row.IsLot ? UiStyle.TextMuted : UiStyle.TextLight;
                _bar.FillColor = row.IsBusiness ? UiStyle.Accent : row.IsLot ? UiStyle.CardBorder : UiStyle.TextSecondary;
                bool hasOwner = row.Owner.Length > 0;
                Owner.Visible = hasOwner;
                if (hasOwner) UiParts.SetText(Owner, row.Owner);
                Root.Height = hasOwner ? BusinessHeight : SingleHeight;
            }
        }

        /// <summary>A drive's label, bar and percentage (Unity's drive row).</summary>
        internal sealed class DriveBar
        {
            private readonly RectangleRuntime _fill;
            private readonly TextRuntime _value;
            private readonly ContainerRuntime _row;

            /// <summary>Shown or not (a creature in the inspector shows its health alone, Epic 10 Part 3, K2.5).</summary>
            public bool Visible
            {
                get => _row.Visible;
                set { if (_row.Visible != value) _row.Visible = value; }
            }

            public DriveBar(ContainerRuntime parent, string label, Color color)
            {
                var row = new ContainerRuntime { WidthUnits = DimensionUnitType.RelativeToParent, Width = 0f, Height = 20f };
                _row = row;
                var name = UiParts.Text(label, UiStyle.TextSecondary, UiText.Body);
                UiParts.CentreVertically(name);
                row.Children.Add(name);
                // The bar runs in the kit's groove (the UI polish plan, U8), its fill inset by the groove's lip
                var track = new ContainerRuntime { X = 80f, WidthUnits = DimensionUnitType.RelativeToParent, Width = -(80f + 46f), Height = 14f };
                UiParts.AddKitFill(track, Simpiens.Presentation.Art.UiKit.Groove, Simpiens.Presentation.Art.UiKit.GrooveCorner, UiStyle.Border);
                UiParts.CentreVertically(track);
                row.Children.Add(track);
                var channel = new ContainerRuntime { X = 2f, Y = 2f, WidthUnits = DimensionUnitType.RelativeToParent, Width = -4f, HeightUnits = DimensionUnitType.RelativeToParent, Height = -4f };
                track.Children.Add(channel);
                _fill = new RectangleRuntime { IsFilled = true, StrokeWidth = 0, FillColor = color, WidthUnits = DimensionUnitType.PercentageOfParent, Width = 0f, HeightUnits = DimensionUnitType.RelativeToParent, Height = 0f };
                channel.Children.Add(_fill);
                _value = UiParts.Text("0%", UiStyle.TextLight, UiText.Small);
                _value.XUnits = GeneralUnitType.PixelsFromLarge;
                _value.XOrigin = HorizontalAlignment.Right;
                UiParts.CentreVertically(_value);
                row.Children.Add(_value);
                parent.Children.Add(row);
            }

            public float Value { get; private set; }

            public void Set(float value)
            {
                Value = value;
                _fill.Width = Math.Clamp(value, 0f, 100f);
                UiParts.SetText(_value, DossierModel.Percent(value));
            }
        }
    }
}
