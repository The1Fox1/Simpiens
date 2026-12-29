using System;
using System.Collections.Generic;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Simpiens.Presentation;
using Simpiens.Presentation.Dashboard;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// Compact corner minimap at bottom-right of the map view (Epic UI-6, UI6-3): shows explored vs uncharted sectors,
    /// hazard tints, crawler/party/fight/caravan markers, active viewport frame, click-to-pan, and a collapse toggle.
    /// </summary>
    public sealed class MinimapView
    {
        public const float CanvasWidth = 192f, CanvasHeight = 112f, PanelWidth = 204f, Padding = 6f, HeaderHeight = 18f;

        private static readonly Color RoomExplored = UiStyle.Hex(0x413932);
        private static readonly Color RoomFacility = UiStyle.Hex(0x4d4237);
        private static readonly Color RoomHazard = UiStyle.Hex(0x523930);
        private static readonly Color RoomShrouded = UiStyle.Hex(0x1e1a17);
        private static readonly Color MarkerCrawler = UiStyle.TextBright;
        private static readonly Color MarkerParty = UiStyle.Success;
        private static readonly Color MarkerFight = UiStyle.Danger;
        private static readonly Color MarkerCaravan = UiStyle.Accent;

        private readonly UiLayer _ui;
        private readonly DashboardModel _model;
        private readonly Action _onChanged;
        private readonly TextRuntime _title;
        private readonly ContainerRuntime _canvas;
        private readonly ContainerRuntime _roomLayer;
        private readonly ContainerRuntime _markerLayer;
        private readonly List<RectangleRuntime> _roomRects = new List<RectangleRuntime>(24);
        private readonly List<RectangleRuntime> _markerRects = new List<RectangleRuntime>(32);
        private readonly RectangleRuntime _camTop, _camBottom, _camLeft, _camRight;

        public MinimapView(UiLayer ui, DashboardModel model, Action onChanged)
        {
            _ui = ui;
            _model = model;
            _onChanged = onChanged;

            Root = new ContainerRuntime
            {
                Name = "minimap-panel",
                WidthUnits = DimensionUnitType.Absolute,
                Width = PanelWidth,
                HeightUnits = DimensionUnitType.RelativeToChildren,
                Height = Padding,
                XUnits = GeneralUnitType.PixelsFromLarge,
                XOrigin = HorizontalAlignment.Right,
                X = -16f,
                YUnits = GeneralUnitType.PixelsFromLarge,
                YOrigin = VerticalAlignment.Bottom,
                Y = -16f,
                HasEvents = true,
                Visible = false,
            };
            UiParts.AddFrame(Root);

            var column = UiParts.Column(4f);
            column.X = Padding;
            column.Y = Padding;
            column.WidthUnits = DimensionUnitType.Absolute;
            column.Width = CanvasWidth;

            var header = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = CanvasWidth,
                Height = HeaderHeight,
            };
            _title = UiParts.Text("FLOOR 1", UiStyle.TextSecondary, UiText.SmallBold);
            _title.Y = 2f;
            header.Children.Add(_title);

            ToggleButton = UiParts.Button("-", 20f, 16f, UiText.SmallBold);
            ToggleButton.Visual.XUnits = GeneralUnitType.PixelsFromLarge;
            ToggleButton.Visual.XOrigin = HorizontalAlignment.Right;
            ToggleButton.Visual.X = 0f;
            ToggleButton.Visual.Y = 1f;
            ToggleButton.Click += (_, _) =>
            {
                _model.Minimap.Collapsed = !_model.Minimap.Collapsed;
                ToggleButton.Text = _model.Minimap.Collapsed ? "+" : "-";
                _onChanged?.Invoke();
            };
            header.Children.Add(ToggleButton.Visual);
            column.Children.Add(header);

            _canvas = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = CanvasWidth,
                HeightUnits = DimensionUnitType.Absolute,
                Height = CanvasHeight,
                ClipsChildren = true,
                HasEvents = true,
            };
            _canvas.Children.Add(new RectangleRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = CanvasWidth,
                HeightUnits = DimensionUnitType.Absolute,
                Height = CanvasHeight,
                IsFilled = true,
                StrokeWidth = 0,
                FillColor = UiStyle.Inset,
            });
            _roomLayer = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = CanvasWidth,
                HeightUnits = DimensionUnitType.Absolute,
                Height = CanvasHeight,
            };
            _markerLayer = new ContainerRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = CanvasWidth,
                HeightUnits = DimensionUnitType.Absolute,
                Height = CanvasHeight,
            };
            _canvas.Children.Add(_roomLayer);
            _canvas.Children.Add(_markerLayer);

            _camTop = CamLine();
            _camBottom = CamLine();
            _camLeft = CamLine();
            _camRight = CamLine();
            _canvas.Children.Add(_camTop);
            _canvas.Children.Add(_camBottom);
            _canvas.Children.Add(_camLeft);
            _canvas.Children.Add(_camRight);
            _canvas.Children.Add(new RectangleRuntime
            {
                WidthUnits = DimensionUnitType.Absolute,
                Width = CanvasWidth,
                HeightUnits = DimensionUnitType.Absolute,
                Height = CanvasHeight,
                IsFilled = false,
                StrokeWidth = 1,
                StrokeColor = UiStyle.Border,
            });

            _canvas.Click += (_, _) =>
            {
                if (_ui == null) return;
                float cw = _canvas.AbsoluteWidth > 0f ? _canvas.AbsoluteWidth : CanvasWidth;
                float ch = _canvas.AbsoluteHeight > 0f ? _canvas.AbsoluteHeight : CanvasHeight;
                float nx = Math.Clamp((_ui.Cursor.XRespectingGumZoomAndBounds() - _canvas.AbsoluteLeft) / cw, 0f, 1f);
                float ny = Math.Clamp((_ui.Cursor.YRespectingGumZoomAndBounds() - _canvas.AbsoluteTop) / ch, 0f, 1f);
                _model.Minimap.PanToNormalized(nx, ny);
                _onChanged?.Invoke();
            };
            column.Children.Add(_canvas);
            Root.Children.Add(column);
        }

        public ContainerRuntime Root { get; }
        public ContainerRuntime Canvas => _canvas;
        public Button ToggleButton { get; }
        public bool IsShown => Root.Visible;
        public bool IsCanvasShown => Root.Visible && _canvas.Visible;
        public int RoomsShown { get; private set; }
        public int MarkersShown { get; private set; }

        public void Bind(WorldViewFrame frame, View view)
        {
            var minimap = _model.Minimap;
            bool show = !_model.PanelsVisible && !_model.AnyWindowOpen && minimap.HasMap;
            if (Root.Visible != show) Root.Visible = show;
            if (!show) return;

            UiParts.SetText(_title, minimap.Title);
            string toggleWord = minimap.Collapsed ? "+" : "-";
            if (ToggleButton.Text != toggleWord) ToggleButton.Text = toggleWord;
            bool canvasOpen = !minimap.Collapsed;
            if (_canvas.Visible != canvasOpen) _canvas.Visible = canvasOpen;
            if (!canvasOpen)
            {
                RoomsShown = 0;
                MarkersShown = 0;
                return;
            }

            minimap.Refresh(frame, view);

            var rooms = minimap.Rooms;
            while (_roomRects.Count < rooms.Count)
            {
                var r = new RectangleRuntime { IsFilled = true, StrokeWidth = 0 };
                _roomRects.Add(r);
                _roomLayer.Children.Add(r);
            }
            for (int i = 0; i < rooms.Count; i++)
            {
                var rm = rooms[i];
                var rect = _roomRects[i];
                rect.X = rm.X * CanvasWidth;
                rect.Y = rm.Y * CanvasHeight;
                rect.Width = Math.Max(2f, rm.Width * CanvasWidth - 1f);
                rect.Height = Math.Max(2f, rm.Height * CanvasHeight - 1f);
                rect.FillColor = !rm.Explored ? RoomShrouded : rm.Hazardous ? RoomHazard : rm.Facility ? RoomFacility : RoomExplored;
                if (!rect.Visible) rect.Visible = true;
            }
            for (int i = rooms.Count; i < _roomRects.Count; i++)
                if (_roomRects[i].Visible) _roomRects[i].Visible = false;
            RoomsShown = rooms.Count;

            var markers = minimap.Markers;
            while (_markerRects.Count < markers.Count)
            {
                var m = new RectangleRuntime { IsFilled = true, StrokeWidth = 0 };
                _markerRects.Add(m);
                _markerLayer.Children.Add(m);
            }
            for (int i = 0; i < markers.Count; i++)
            {
                var mk = markers[i];
                var rect = _markerRects[i];
                float size = mk.Kind == MinimapMarkerKind.Fight ? 5f : mk.Kind == MinimapMarkerKind.Crawler ? 3f : 4f;
                rect.Width = size;
                rect.Height = size;
                rect.X = Math.Clamp(mk.X * CanvasWidth - size * 0.5f, 1f, CanvasWidth - size - 1f);
                rect.Y = Math.Clamp(mk.Y * CanvasHeight - size * 0.5f, 1f, CanvasHeight - size - 1f);
                rect.FillColor = mk.Kind switch
                {
                    MinimapMarkerKind.Fight => MarkerFight,
                    MinimapMarkerKind.Party => MarkerParty,
                    MinimapMarkerKind.Caravan => MarkerCaravan,
                    _ => MarkerCrawler,
                };
                if (!rect.Visible) rect.Visible = true;
            }
            for (int i = markers.Count; i < _markerRects.Count; i++)
                if (_markerRects[i].Visible) _markerRects[i].Visible = false;
            MarkersShown = markers.Count;

            var cam = minimap.CameraBox;
            bool hasCam = cam.Valid;
            _camTop.Visible = _camBottom.Visible = _camLeft.Visible = _camRight.Visible = hasCam;
            if (hasCam)
            {
                float w = Math.Clamp(Math.Max(4f, cam.Width * CanvasWidth), 4f, CanvasWidth);
                float h = Math.Clamp(Math.Max(4f, cam.Height * CanvasHeight), 4f, CanvasHeight);
                float x = Math.Clamp(cam.X * CanvasWidth, 0f, CanvasWidth - w);
                float y = Math.Clamp(cam.Y * CanvasHeight, 0f, CanvasHeight - h);
                SetCamRect(_camTop, x, y, w, 1f);
                SetCamRect(_camBottom, x, y + h - 1f, w, 1f);
                SetCamRect(_camLeft, x, y, 1f, h);
                SetCamRect(_camRight, x + w - 1f, y, 1f, h);
            }
        }

        private static RectangleRuntime CamLine() => new RectangleRuntime { IsFilled = true, StrokeWidth = 0, FillColor = UiStyle.Accent, Visible = false };

        private static void SetCamRect(RectangleRuntime r, float x, float y, float w, float h)
        {
            r.X = x; r.Y = y; r.Width = w; r.Height = h;
        }
    }
}
