using System.Collections;
using System.Linq;
using Nobet.Core.Dispatching;
using Nobet.Core.Heroes;
using Nobet.Core.Stats;
using Nobet.UnityAdapter.Map;
using Nobet.UnityAdapter.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Nobet.UnityAdapter
{
    /// <summary>
    /// The only gameplay MonoBehaviour. Builds the map-based console UI, forwards clicks to the
    /// <see cref="DispatchGame"/> facade and redraws when the facade raises events (Observer).
    /// No game rule lives here: everything that decides outcomes is in Nobet.Core.
    ///
    /// Layout: the Istanbul map fills the top two-thirds of the screen (translucent top bar and
    /// call panel float over it); the bottom third is a translucent section holding large,
    /// portrait-only hero cards. Clicking a card opens a centred hero window with one tab per hero.
    /// </summary>
    public sealed class DispatchController : MonoBehaviour
    {
        private const float StripFraction = 1f / 3f;   // bottom third of the screen = hero cards
        private const float TopBarHeight = 56f;
        private const float Margin = 16f;
        private const float CallPanelWidth = 540f;
        private const float CardWidth = 236f;
        private const float CardHeight = 300f;
        private const float CardSpacing = 26f;
        private const float DetailWidth = 1000f;
        private const float TravelSeconds = 1.8f;

        /// <summary>Turkish casing (i → İ, ı → I) for upper-case labels.</summary>
        private static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");

        private static readonly Color SuperColor = Palette.Hex("#C4AD7D");

        private DispatchGame game;
        public DispatchGame Game => game;

        private RectTransform root;
        private RectTransform mapImage;
        private RectTransform markerLayer;
        private RectTransform travelLayer;
        private RectTransform callPanel;
        private RectTransform callContent;
        private RectTransform cardStrip;
        private RectTransform detailLayer;
        private RectTransform detailWindow;
        private RectTransform modalLayer;
        private Text topMission;
        private Text topClock;
        private Text topScore;
        private Text topCoffee;

        private Hero selectedHero;
        private bool callPanelOpen = false;
        private bool callOnRight;
        private bool travelling;

        private void Start()
        {
            BuildShell();
            NewGame();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && selectedHero != null) SelectHero(null);
        }

        // ================================================================== setup

        private void NewGame()
        {
            var roster = ContentLoader.LoadHeroes();
            var campaign = ContentLoader.LoadCampaign();
            if (roster == null || campaign == null) return;

            if (game != null)
            {
                game.PhaseChanged -= OnPhaseChanged;
                game.TeamChanged -= RefreshAll;
            }

            game = DispatchGame.FromContent(campaign, roster);
            game.PhaseChanged += OnPhaseChanged;
            game.TeamChanged += RefreshAll;

            selectedHero = null;
            callPanelOpen = false;
            UiKit.Clear(travelLayer);
            RefreshAll();
            ShowIntro();
        }

        private void BuildShell()
        {
            var canvasGo = new GameObject("NobetCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            canvasGo.GetComponent<Canvas>().pixelPerfect = false;

            var bg = UiKit.Panel("Background", canvasGo.transform, Palette.Background);
            root = bg.rectTransform.Stretch();

            BuildMap();
            BuildTopBar();

            // Call panel (floats over the map, left by default)
            var call = UiKit.Glass("CallPanel", root, Palette.Panel);
            callPanel = call.rectTransform;
            callContent = UiKit.Node("Content", callPanel).Stretch(18, 14, 18, 14);
            UiKit.VList(callContent, 5);

            // Bottom third: translucent section with the hero cards
            var strip = UiKit.Panel("CardSection", root, Color.clear);
            cardStrip = strip.rectTransform;
            cardStrip.anchorMin = Vector2.zero;
            cardStrip.anchorMax = new Vector2(1, StripFraction);
            cardStrip.offsetMin = cardStrip.offsetMax = Vector2.zero;
            // Card positions are animated individually as a curved overlapping hand.

            // Hero window (centre of the screen) over a dimmed background
            detailLayer = UiKit.Node("HeroWindow", root).Stretch();
            var dim = UiKit.Panel("Dim", detailLayer, new Color(0, 0, 0, 0.45f));
            dim.rectTransform.Stretch();
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(() => SelectHero(null));

            var window = UiKit.Glass("Window", detailLayer, Palette.PanelSolid);
            detailWindow = window.rectTransform;
            detailWindow.anchorMin = detailWindow.anchorMax = detailWindow.pivot = new Vector2(0.5f, 0.5f);
            detailWindow.sizeDelta = new Vector2(DetailWidth, 0);
            UiKit.VList(window, 0, 0);
            window.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            detailWindow.gameObject.AddComponent<CanvasGroup>();
            detailWindow.gameObject.AddComponent<DossierReveal>();
            detailLayer.gameObject.SetActive(false);

            modalLayer = UiKit.Node("Modals", root).Stretch();
        }

        private void BuildMap()
        {
            // Preserve the original map viewport. Extend only the sea behind the roster.
            var sea = UiKit.Node("SeaContinuation", root);

            sea.anchorMin = Vector2.zero;
            sea.anchorMax = new Vector2(1, StripFraction);
            sea.offsetMin = sea.offsetMax = Vector2.zero;

            var area = UiKit.Node("MapArea", root);
            area.anchorMin = new Vector2(0, StripFraction);
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            area.gameObject.AddComponent<RectMask2D>();

            var tex = MapTextureBuilder.Build(2048);
            mapImage = UiKit.Node("MapImage", area);
            mapImage.anchorMin = mapImage.anchorMax = new Vector2(0.5f, 0.5f);
            mapImage.pivot = new Vector2(0.5f, 0.5f);
            var raw = mapImage.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            var fitter = mapImage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = tex.width / (float)tex.height;
            var waterGrid = sea.gameObject.AddComponent<SeaGridContinuation>();
            waterGrid.Map = mapImage;
            waterGrid.MapTextureWidth = tex.width;
            waterGrid.MapTextureHeight = tex.height;

            foreach (var d in IstanbulMap.Districts)
            {
                var t = UiKit.Label(mapImage, d.Name, d.Major ? 15 : 13,
                    new Color(1f, 1f, 1f, d.Major ? 0.30f : 0.14f), TextAnchor.MiddleCenter, FontStyle.Bold);
                t.rectTransform.PlaceAt(IstanbulMap.ToUv(d.Lat, d.Lon), new Vector2(240, 22));
            }
            foreach (var w in IstanbulMap.Waters)
            {
                var t = UiKit.Label(mapImage, w.Name, w.Major ? 16 : 12, new Color(0.66f, 0.72f, 0.72f, 0.45f),
                    TextAnchor.MiddleCenter, FontStyle.Italic);
                t.rectTransform.PlaceAt(IstanbulMap.ToUv(w.Lat, w.Lon), new Vector2(240, 22));
            }

            markerLayer = UiKit.Node("Markers", mapImage).Stretch();
            travelLayer = UiKit.Node("Travel", mapImage).Stretch();
        }

        private void BuildTopBar()
        {
            var top = UiKit.Glass("TopBar", root);
            var trt = top.rectTransform;
            trt.anchorMin = new Vector2(0, 1);
            trt.anchorMax = new Vector2(1, 1);
            trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(0, TopBarHeight);
            trt.anchoredPosition = Vector2.zero;
            UiKit.HList(top, 28, 0, TextAnchor.MiddleLeft).padding = new RectOffset(26, 26, 0, 0);

            UiKit.Label(top.transform, UiKit.Colorize("NIGHT SHIFT", Palette.Accent) + UiKit.Colorize("   HERO DISPATCH · İSTANBUL", Palette.TextDim),
                24, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold).Size(560, TopBarHeight);
            topMission = UiKit.Label(top.transform, "", 21, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            topMission.Size(flexW: 1, height: TopBarHeight);
            topClock = UiKit.Label(top.transform, "", 21, Palette.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            topClock.Size(110, TopBarHeight);
            topScore = UiKit.Label(top.transform, "", 19, Palette.TextDim, TextAnchor.MiddleRight);
            topScore.Size(170, TopBarHeight);
            topCoffee = UiKit.Label(top.transform, "", 19, Palette.Warn, TextAnchor.MiddleRight, FontStyle.Bold);
            topCoffee.Size(120, TopBarHeight);
        }

        // ================================================================== observer callbacks

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Planning)
            {
                callPanelOpen = false;
                UiKit.Clear(travelLayer);
                CloseModal();
            }
            RefreshAll();
            switch (phase)
            {
                case GamePhase.Disruption: ShowDisruption(); break;
                case GamePhase.RewindOffer: ShowRewindOffer(); break;
                case GamePhase.Debrief: ShowDebrief(); break;
                case GamePhase.CampaignEnd: ShowEnding(); break;
            }
        }

        private void RefreshAll()
        {
            if (game == null) return;
            RefreshTopBar();
            RefreshMarkers();
            RefreshCards();
            RefreshCallPanel();
            RefreshDetail();
        }

        // ================================================================== top bar

        private void RefreshTopBar()
        {
            var m = game.CurrentMission;
            topMission.text = m == null
                ? game.Title
                : $"ÇAĞRI {game.MissionNumber}/{game.MissionCount}  ·  {m.Title.ToUpper(Tr)}";
            int minutes = game.StartHour * 60 + Mathf.Max(0, game.MissionNumber - 1) * 70;
            topClock.text = $"{(minutes / 60) % 24:00}:{minutes % 60:00}";
            topScore.text = $"Başarılı {game.Successes}/{game.Completed.Count}";
            topCoffee.text = $"KAHVE ×{game.Coffee.Remaining}";
        }

        // ================================================================== map markers

        private Vector2 HqUv => IstanbulMap.ToUv(game.HqLatitude, game.HqLongitude);

        private void RefreshMarkers()
        {
            UiKit.Clear(markerLayer);

            // Headquarters
            var hqRing = UiKit.Dot("HQRing", markerLayer, new Color(Palette.Info.r, Palette.Info.g, Palette.Info.b, 0.22f), 30);
            hqRing.rectTransform.PlaceAt(HqUv, new Vector2(30, 30));
            hqRing.raycastTarget = false;
            var hq = UiKit.Dot("HQ", markerLayer, Palette.Info, 14);
            hq.rectTransform.PlaceAt(HqUv, new Vector2(14, 14));
            hq.raycastTarget = false;
            var hqLabel = UiKit.Label(markerLayer, game.HqName, 13, new Color(Palette.Info.r, Palette.Info.g, Palette.Info.b, 0.9f), TextAnchor.UpperCenter, FontStyle.Bold);
            hqLabel.rectTransform.PlaceAt(HqUv, new Vector2(300, 20));
            hqLabel.rectTransform.anchoredPosition = new Vector2(0, -24);

            // Finished calls
            for (int i = 0; i < game.Completed.Count; i++)
            {
                var r = game.Completed[i];
                var uv = IstanbulMap.ToUv(r.Mission.Latitude, r.Mission.Longitude);
                var dot = UiKit.Dot("Done", markerLayer, r.Success ? Palette.Good : Palette.Bad, 22);
                dot.rectTransform.PlaceAt(uv, new Vector2(22, 22));
                dot.raycastTarget = false;
                UiKit.Label(dot.transform, (i + 1).ToString(), 13, Palette.Background, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Stretch();
            }

            // Active call
            var m = game.CurrentMission;
            bool active = m != null && (game.Phase == GamePhase.Planning || game.Phase == GamePhase.Disruption || game.Phase == GamePhase.RewindOffer);
            if (!active) return;

            var cuv = IstanbulMap.ToUv(m.Latitude, m.Longitude);
            var ring = UiKit.Dot("Pulse", markerLayer, new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.7f), 26);
            ring.rectTransform.PlaceAt(cuv, new Vector2(26, 26));
            ring.raycastTarget = false;
            ring.gameObject.AddComponent<Pulse>();

            var core = UiKit.Dot("Call", markerLayer, Palette.Accent, 26);
            core.rectTransform.PlaceAt(cuv, new Vector2(26, 26));
            UiKit.Label(core.transform, "!", 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Stretch();
            var btn = core.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => { if (game.Phase != GamePhase.Planning || travelling) return; selectedHero = null; callPanelOpen = true; RefreshDetail(); RefreshCards(); RefreshCallPanel(); });

            var tag = UiKit.Glass("CallTag", markerLayer, Palette.PanelSolid);
            tag.raycastTarget = false;
            tag.rectTransform.PlaceAt(cuv, new Vector2(320, 46));
            // Label goes to the right of the marker, or to the left near the east edge of the map.
            bool flip = cuv.x > 0.78f;
            tag.rectTransform.pivot = new Vector2(flip ? 1 : 0, 0.5f);
            tag.rectTransform.anchoredPosition = new Vector2(flip ? -24 : 24, 0);
            var tagText = UiKit.Label(tag.transform,
                $"<b>{m.Title.ToUpper(Tr)}</b>\n<size=12>{m.Location}</size>", 15, Palette.Text, TextAnchor.MiddleLeft);
            tagText.rectTransform.Stretch(12, 4, 8, 4);
        }

        // ================================================================== hero cards (bottom third)

        private void RefreshCards()
        {
            UiKit.Clear(cardStrip);
            for (int i = 0; i < game.Heroes.Count; i++) {
                var hero = game.Heroes[i];
                if (hero == selectedHero) continue;
                BuildCard(hero);
                var rt = (RectTransform)cardStrip.GetChild(cardStrip.childCount - 1);
                float offset = i - (game.Heroes.Count - 1) * .5f;
                rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
                rt.pivot = new Vector2(.5f, .5f);
                rt.sizeDelta = new Vector2(CardWidth, CardHeight);
                rt.gameObject.AddComponent<DeckCardMotion>().Init(new Vector2(offset * (CardWidth + 16f), 4f), 0f, i);
            }
        }

        private void BuildCard(Hero hero)
        {
            bool assigned = game.IsAssigned(hero);
            bool selected = hero == selectedHero;
            var tint = Palette.Hex(hero.ColorHex);

            // The card is only the portrait. Frame colour = the hero's colour; brighter when in the team.
            var card = UiKit.Panel("Card_" + hero.Id, cardStrip, Color.clear);
            card.Size(CardWidth, CardHeight);
            UiKit.FillPortrait(card.rectTransform, PortraitProvider.KeyFor(hero), hero.Codename, assigned ? 5 : 3, CardWidth / CardHeight);

            bool superCard = hero.CardState == CardState.Super;
            if (selected || superCard)
            {
                var o = card.gameObject.AddComponent<Outline>();
                o.effectColor = selected ? Color.white : SuperColor;
                o.effectDistance = new Vector2(3, -3);
            }
            if (superCard)
            {
                var tag = UiKit.Panel("SuperTag", card.transform, SuperColor);
                var trt = tag.rectTransform;
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.sizeDelta = new Vector2(96, 24);
                trt.anchoredPosition = Vector2.zero;
                tag.raycastTarget = false;
                UiKit.Label(tag.transform, "SÜPER", 15, Palette.Background, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Stretch();
            }

            // Heroes who can't be sent: light dim (so the injured art stays visible) + a band with the reason.
            if (!hero.IsAvailable && !assigned)
            {
                var shade = UiKit.Panel("Shade", card.transform, new Color(0, 0, 0, hero.IsInjured ? 0.15f : 0.4f));
                shade.rectTransform.Stretch(3, 3, 3, 8);
                shade.raycastTarget = false;
                var band = UiKit.Panel("Band", card.transform, new Color(0, 0, 0, 0.72f));
                var brt = band.rectTransform;
                brt.anchorMin = new Vector2(0, 0);
                brt.anchorMax = new Vector2(1, 0);
                brt.pivot = new Vector2(0.5f, 0);
                brt.sizeDelta = new Vector2(-6, 40);
                brt.anchoredPosition = new Vector2(0, 8);
                band.raycastTarget = false;
                string shortText = hero.Condition.DisplayName.ToUpper(Tr) +
                                   (hero.Condition.MissionsRemaining > 0 ? $" · {hero.Condition.MissionsRemaining}" : "");
                UiKit.Label(band.transform, shortText, 17, Labels.ConditionColor(hero.Condition), TextAnchor.MiddleCenter, FontStyle.Bold)
                    .rectTransform.Stretch();
            }
            if (assigned)
            {
                var badge = UiKit.Dot("Assigned", card.transform, tint, 22);
                badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1, 1);
                badge.rectTransform.anchoredPosition = new Vector2(-20, -20);
                badge.raycastTarget = false;
            }
            if (hero.UnspentPoints > 0)
            {
                var pts = UiKit.Dot("Points", card.transform, Palette.Good, 26);
                pts.rectTransform.anchorMin = pts.rectTransform.anchorMax = new Vector2(0, 1);
                pts.rectTransform.anchoredPosition = new Vector2(20, -20);
                pts.raycastTarget = false;
                UiKit.Label(pts.transform, "+", 19, Palette.Background, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Stretch();
            }

            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            btn.onClick.AddListener(() => {
                if (callPanelOpen && game.Phase == GamePhase.Planning && !travelling)
                {
                    if (!game.IsAssigned(hero) && game.CanAssign(hero)) game.ToggleHero(hero);
                    return;
                }
                SelectHero(selectedHero == hero ? null : hero);
            });
        }

        // ================================================================== hero window (centre, tabbed)

        /// <summary>Opens the centred hero window on this hero's tab (null closes it).</summary>
        public void SelectHero(Hero hero)
        {
            selectedHero = hero;
            RefreshCards();
            RefreshDetail();
        }

        private bool ModalOpen()
        {
            foreach (Transform child in modalLayer)
                if (child.gameObject.activeSelf && child.name != "InputBlock") return true;
            return false;
        }

        private void RefreshDetail()
        {
            UiKit.Clear(detailWindow);
            if (selectedHero == null || travelling || ModalOpen())
            {
                detailLayer.gameObject.SetActive(false);
                return;
            }
            detailLayer.gameObject.SetActive(true);

            // Transparent navigation replaces the character tabs.
            var nav = UiKit.Node("Navigation", detailWindow);
            nav.Size(height: 48);
            UiKit.HList(nav, 12, 8).childForceExpandWidth = false;
            UiKit.Button(nav, "‹", Color.clear, () => NavigateHero(-1), 36).Size(56, 40);
            UiKit.Label(nav, "PERSONEL DOSYASI", 15, Palette.TextDim, TextAnchor.MiddleCenter).Size(flexW: 1, height: 40);
            UiKit.Button(nav, "›", Color.clear, () => NavigateHero(1), 36).Size(56, 40);
            UiKit.Button(nav, "×", Color.clear, () => SelectHero(null), 26).Size(48, 40);

            BuildHeroPage(selectedHero);
        }

        private void NavigateHero(int direction)
        {
            int index = 0;
            for (int i = 0; i < game.Heroes.Count; i++) if (game.Heroes[i] == selectedHero) index = i;
            SelectHero(game.Heroes[(index + direction + game.Heroes.Count) % game.Heroes.Count]);
            var reveal = detailWindow.GetComponent<DossierReveal>();
            reveal.enabled = false; reveal.enabled = true;
        }

        private void BuildHeroPage(Hero hero)
        {
            var tint = Palette.Hex(hero.ColorHex);
            bool assigned = game.IsAssigned(hero);

            var body = UiKit.Node("Body", detailWindow);
            var bh = UiKit.HList(body, 28, 26, TextAnchor.UpperLeft);
            bh.childForceExpandHeight = false;

            var frame = UiKit.Panel("Portrait", body, Color.clear);
            frame.Size(300, 400);
            frame.raycastTarget = false;
            UiKit.FillPortrait(frame.rectTransform, PortraitProvider.KeyFor(hero), hero.Codename, 0, 3f / 4f);

            var col = UiKit.Node("Info", body);
            col.Size(flexW: 1);
            UiKit.VList(col, 7);

            UiKit.Label(col, hero.Codename, 34, tint).Size(height: 40);
            string cond = assigned ? "EKİPTE" : Labels.Condition(hero.Condition).ToUpper(Tr);
            UiKit.Label(col, cond, 16, assigned ? tint : Labels.ConditionColor(hero.Condition), TextAnchor.MiddleLeft, FontStyle.Bold).Size(height: 22);

            var eff = hero.EffectiveStats;
            var radarArea = UiKit.Node("AbilityRadar", col);
            radarArea.Size(height: 245, flexW: 1);
            var chart = UiKit.Node("Radar", radarArea);
            chart.anchorMin = chart.anchorMax = new Vector2(.5f, .5f);
            chart.sizeDelta = new Vector2(300, 245);
            chart.gameObject.AddComponent<CanvasRenderer>();
            var radar = chart.gameObject.AddComponent<StatRadar>();
            var radarStats = new[] { StatType.Force, StatType.Speed, StatType.Charisma, StatType.Intellect, StatType.Grit };
            radar.SetValues(radarStats.Select(stat => (float)eff[stat]).ToArray());
            int axis = 0;
            foreach (var stat in radarStats)
            {
                Vector2 direction = StatRadar.Axis(axis++);
                var label = UiKit.Label(chart, Labels.Long(stat),
                    14, Palette.Text, TextAnchor.MiddleCenter);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f,.5f);
                label.rectTransform.sizeDelta = new Vector2(150, 28);
                label.rectTransform.anchoredPosition = new Vector2(direction.x * 145f, direction.y * 103f);
            }

            var stress = UiKit.Node("Stress", col);
            stress.Size(height: 22);
            UiKit.HList(stress, 12);
            UiKit.Label(stress, hero.IsStressed ? "Stres (−1)" : "Stres", 16, hero.IsStressed ? Palette.Bad : Palette.TextDim, TextAnchor.MiddleLeft).Size(130, 22);
            UiKit.Bar(stress, hero.Stress / 100f, hero.IsStressed ? Palette.Bad : Palette.Warn, 6, Hero.StressedThreshold / 100f, Palette.TextDim);
            UiKit.Label(stress, hero.Stress.ToString(), 16, Palette.TextDim, TextAnchor.MiddleRight).Size(30, 22);

            UiKit.Label(col, hero.Bio, 16, Palette.TextDim).Size(height: 68);

            if (game.Phase != GamePhase.Planning) return;

            var actions = UiKit.Node("Actions", col);
            actions.Size(height: 48);
            UiKit.HList(actions, 10).childForceExpandWidth = true;
            if (assigned)
                UiKit.Button(actions, "EKİPTEN ÇIKAR", Palette.PanelLight, () => game.ToggleHero(hero), 18).Size(flexW: 1, height: 48);
            else
            {
                var add = UiKit.Button(actions, "EKİBE EKLE", Palette.Accent, () => game.ToggleHero(hero), 18);
                add.Size(flexW: 1, height: 48);
                add.interactable = game.CanAssign(hero);
            }
            if (game.CanUseCoffee(hero))
                UiKit.Button(actions, $"KAHVE VER ({game.Coffee.Remaining})", Palette.AccentDark, () => game.UseCoffee(hero), 16).Size(flexW: 1, height: 48);
            if (hero.UnspentPoints > 0)
                UiKit.Button(actions, $"+{hero.UnspentPoints} PUAN", new Color(0.3f, 0.84f, 0.6f, 0.35f), () => ShowPoints(hero), 16).Size(flexW: 1, height: 48);
        }

        // ================================================================== call panel (over the map)

        private void RefreshCallPanel()
        {
            UiKit.Clear(callContent);
            var m = game.CurrentMission;
            bool show = m != null && game.Phase == GamePhase.Planning && callPanelOpen && !travelling;
            callPanel.gameObject.SetActive(show);
            if (!show) return;

            // One centered mission dossier, with the roster below remaining clickable.
            callPanel.anchorMin = callPanel.anchorMax = new Vector2(.5f, .5f);
            callPanel.pivot = new Vector2(.5f, .5f);
            callPanel.sizeDelta = new Vector2(740f, 610f);
            callPanel.anchoredPosition = new Vector2(0, 135f);

            var head = UiKit.Node("Head", callContent);
            head.Size(height: 22);
            UiKit.HList(head, 8);
            UiKit.Label(head, $"AKTİF ÇAĞRI  ·  {game.MissionNumber}/{game.MissionCount}", 14, Palette.Accent, TextAnchor.MiddleLeft, FontStyle.Bold).Size(flexW: 1, height: 22);
            UiKit.Button(head, "×", Palette.PanelLight, () => { callPanelOpen = false; RefreshCallPanel(); }, 16).Size(30, 22);

            UiKit.Label(callContent, m.Title, 30, Palette.Text, TextAnchor.UpperLeft, FontStyle.Bold).Size(height: 36);
            UiKit.Label(callContent, m.Location, 15, Palette.TextDim).Size(height: 22);
            UiKit.Label(callContent, m.Briefing, 15, Palette.Text).Size(height: 60);
            foreach (var note in m.BriefingNotes) UiKit.Label(callContent, "» " + note, 13, Palette.Warn).Size(height: 20);

            var preview = game.PreviewChance();
            UiKit.Label(callContent, "EKİP / GEREKSİNİM", 12, Palette.TextDim, TextAnchor.LowerLeft, FontStyle.Bold).Size(height: 18);
            foreach (var s in StatBlock.All)
            {
                int need = m.Requirements[s];
                int have = preview.TeamStats[s];
                var row = UiKit.Node("Req_" + s, callContent);
                row.Size(height: 19);
                UiKit.HList(row, 10);
                UiKit.Label(row, Labels.Long(s), 14, Labels.StatColor(s), TextAnchor.MiddleLeft, FontStyle.Bold).Size(100, 19);
                var color = have >= need ? Palette.Good : (have > 0 ? Palette.Warn : Palette.Stroke);
                UiKit.Bar(row, have / 10f, color, 7, need / 10f, Palette.Text);
                UiKit.Label(row, need == 0 ? $"{have}/–" : $"{have}/{need}", 14, have >= need ? Palette.Good : Palette.Text, TextAnchor.MiddleRight, FontStyle.Bold).Size(46, 19);
            }

            UiKit.Label(callContent, $"EKİP  {game.Team.Count}/{m.Slots}   ·   Karttan ekle · Üye portresinden çıkar", 12, Palette.TextDim, TextAnchor.LowerLeft, FontStyle.Bold).Size(height: 18);
            var slots = UiKit.Node("Slots", callContent);
            slots.Size(height: 60);
            UiKit.HList(slots, 8);
            for (int i = 0; i < m.Slots; i++)
            {
                if (i < game.Team.Count)
                {
                    var hero = game.Team[i];
                    var frame = UiKit.Panel("Slot", slots, Palette.Hex(hero.ColorHex));
                    frame.Size(48, 60);
                    UiKit.FillPortrait(frame.rectTransform, PortraitProvider.KeyFor(hero), hero.Codename.Substring(0, 1), 2, 48f / 60f);
                    var b = frame.gameObject.AddComponent<Button>();
                    b.targetGraphic = frame;
                    b.onClick.AddListener(() => game.ToggleHero(hero));
                }
                else
                {
                    var empty = UiKit.Panel("Empty", slots, Palette.PanelLight);
                    empty.Size(48, 60);
                    UiKit.Label(empty.transform, "+", 22, Palette.TextDim, TextAnchor.MiddleCenter).rectTransform.Stretch();
                }
            }

            // Fail-safe: nobody can be sent.
            if (game.NoOneAvailable)
            {
                string hint = game.Coffee.Remaining > 0 && game.Heroes.Any(h => game.CanUseCoffee(h))
                    ? "Gönderilebilecek kimse yok. Dinlenen birine kahve verebilir ya da herkesi zorunlu mesaiye çağırabilirsin."
                    : "Gönderilebilecek kimse yok.";
                UiKit.Label(callContent, hint, 13, Palette.Warn);
                var fallback = UiKit.Node("Fallback", callContent);
                fallback.Size(height: 40);
                UiKit.HList(fallback, 10).childForceExpandWidth = true;
                if (game.CanRecallResting)
                    UiKit.Button(fallback, $"ZORUNLU MESAİ  (+{DispatchGame.RecallStress} stres)", Palette.AccentDark, () => game.RecallResting(), 15).Size(flexW: 1, height: 40);
                if (game.CanForfeit)
                    UiKit.Button(fallback, "ÇAĞRIYI KAÇIR", Palette.AccentDark, () => game.Forfeit(), 15).Size(flexW: 1, height: 40);
            }

            UiKit.Node("ActionSpacer", callContent).Size(flexH: 1);

            // Chance + actions on one row.
            var bottom = UiKit.Node("Bottom", callContent);
            bottom.Size(height: 54);
            UiKit.HList(bottom, 10);
            bool any = game.Team.Count > 0;
            var chanceColor = preview.FinalChance >= 75 ? Palette.Good : preview.FinalChance >= 45 ? Palette.Warn : Palette.Bad;
            UiKit.Label(bottom, any ? $"%{preview.FinalChance}" : "%–", 38, any ? chanceColor : Palette.Stroke, TextAnchor.MiddleLeft, FontStyle.Bold).Size(96, 54);
            string detail = any
                ? $"Kapsama %{preview.CoveragePercent}" + (preview.SynergyBonus > 0 ? $"\nUyum +%{preview.SynergyBonus}" : "") + $"\nTavan %{preview.Cap}"
                : "Başarı şansı";
            if (m.HasDisruption) detail += "\n" + UiKit.Colorize("Ani gelişme var", Palette.Warn);
            UiKit.Label(bottom, detail, 12, Palette.TextDim, TextAnchor.MiddleLeft).Size(flexW: 1, height: 54);
            var undo = UiKit.Button(bottom, "GERİ AL", Palette.PanelLight, () => game.Undo(), 15);
            undo.Size(96, 46);
            undo.interactable = game.CanUndo;
            var go = UiKit.Button(bottom, "GÖNDER", Palette.Accent, DispatchWithTravel, 20);
            go.Size(150, 46);
            go.interactable = game.CanDispatch;
        }

        // ================================================================== dispatch + travel animation

        /// <summary>Animates the team from HQ to the incident, then dispatches it.</summary>
        public void DispatchWithTravel()
        {
            if (game == null || !game.CanDispatch || travelling) return;
            StartCoroutine(Travel());
        }

        private IEnumerator Travel()
        {
            travelling = true;
            selectedHero = null;
            RefreshCards();
            RefreshCallPanel();
            RefreshDetail();

            var blocker = UiKit.Panel("InputBlock", modalLayer, new Color(0, 0, 0, 0));
            blocker.rectTransform.Stretch();

            var m = game.CurrentMission;
            Vector2 from = HqUv;
            Vector2 to = IstanbulMap.ToUv(m.Latitude, m.Longitude);

            // Route line from HQ to the incident.
            var size = mapImage.rect.size;
            var delta = new Vector2((to.x - from.x) * size.x, (to.y - from.y) * size.y);
            var route = UiKit.Panel("Route", travelLayer, new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.55f));
            var rrt = route.rectTransform;
            rrt.anchorMin = rrt.anchorMax = from;
            rrt.pivot = new Vector2(0, 0.5f);
            rrt.sizeDelta = new Vector2(delta.magnitude, 3);
            rrt.anchoredPosition = Vector2.zero;
            rrt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            route.raycastTarget = false;

            var tokens = game.Team.Select(hero =>
            {
                var dot = UiKit.Dot("Token_" + hero.Id, travelLayer, Palette.Hex(hero.ColorHex), 22);
                dot.raycastTarget = false;
                UiKit.Label(dot.transform, hero.Codename.Substring(0, 1), 13, Palette.Background, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform.Stretch();
                return dot.rectTransform;
            }).ToList();

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / TravelSeconds;
                for (int i = 0; i < tokens.Count; i++)
                {
                    float lag = i * 0.08f;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - lag) / (1f - lag)));
                    tokens[i].PlaceAt(Vector2.Lerp(from, to, k), new Vector2(22, 22));
                    tokens[i].anchoredPosition = new Vector2((i - (tokens.Count - 1) / 2f) * 16f * k, 0);
                }
                yield return null;
            }

            Destroy(blocker.gameObject);
            blocker.gameObject.SetActive(false);
            travelling = false;
            game.Dispatch();
        }

        // ================================================================== modals

        private RectTransform OpenModal(float width)
        {
            CloseModal();
            detailLayer.gameObject.SetActive(false);
            var overlay = UiKit.Panel("Overlay", modalLayer, Palette.Overlay);
            overlay.rectTransform.Stretch();

            var box = UiKit.Glass("Box", overlay.transform, Palette.PanelSolid);
            var rt = box.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 0);
            UiKit.VList(box, 12, 36).childForceExpandWidth = true;
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UiKit.Panel("Strip", box.transform, Palette.Accent).Size(height: 3);
            return rt;
        }

        private void CloseModal()
        {
            for (int i = modalLayer.childCount - 1; i >= 0; i--)
            {
                var child = modalLayer.GetChild(i);
                if (child.name == "InputBlock") continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private static Text Para(Transform parent, string text, int size, Color color, FontStyle style = FontStyle.Normal,
                                 TextAnchor align = TextAnchor.UpperLeft) =>
            UiKit.Label(parent, text, size, color, align, style);

        private void ShowIntro()
        {
            var box = OpenModal(1000);
            Para(box, game.Title, 44, Palette.Text, FontStyle.Bold);
            Para(box, game.Intro, 22, Palette.Text);
            Para(box, "Nasıl oynanır: Haritada yanıp sönen işaret aktif çağrıdır; tıklayınca görev paneli açılır. Alttaki kartlara tıklayıp karakter dosyasına bak, " +
                      "oklarla diğer karakterlere geç ve \"Ekibe ekle\" ile ekibi kur, ardından GÖNDER'e bas. Ekip, çağrının gereksinimlerini ne kadar karşılarsa başarı şansı o kadar artar. " +
                      "Görevden dönen karakter bir çağrı boyunca dinlenir; başarısız görevden dönen yaralanır ve iki çağrı boyunca kullanılamaz.",
                 17, Palette.TextDim);
            UiKit.Button(box, "VARDİYAYA BAŞLA", Palette.Accent, () => { CloseModal(); game.Start(); }, 24).Size(height: 64);
        }

        private void ShowDisruption()
        {
            var m = game.CurrentMission;
            var box = OpenModal(1050);
            Para(box, "ANİ GELİŞME  ·  " + m.Location, 17, Palette.Accent, FontStyle.Bold);
            Para(box, m.Title, 34, Palette.Text, FontStyle.Bold);
            Para(box, m.Disruption.Text, 22, Palette.Text);
            Para(box, "Nasıl müdahale edilecek? Ekipteki en uygun karakter otomatik seçilir.", 16, Palette.TextDim);

            var previews = game.PreviewDisruption();
            for (int i = 0; i < previews.Count; i++)
            {
                int index = i;
                var p = previews[i];
                var color = p.Chance >= 100 ? Palette.Good : p.Chance >= 60 ? Palette.Warn : Palette.Bad;
                string who = p.BestHero != null ? p.BestHero.Codename : "-";
                string label = $"{p.Option.Text}\n<size=15><color=#{ColorUtility.ToHtmlStringRGB(Palette.TextDim)}>" +
                               $"{Labels.Long(p.Option.Stat)} kontrolü · eşik {p.Option.Threshold} · {who}: {p.EffectiveValue}</color>  " +
                               $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>şans %{p.Chance}</color></size>";
                UiKit.Button(box, label, Palette.PanelLight, () => game.ResolveDisruption(index), 21).Size(height: 80);
            }
        }

        private void ShowRewindOffer()
        {
            var r = game.LastResult;
            var box = OpenModal(950);
            Para(box, "GÖREV BAŞARISIZ...", 36, Palette.Bad, FontStyle.Bold);
            Para(box, $"Şans %{r.Breakdown.FinalChance} idi, zar {r.Roll} geldi.", 19, Palette.TextDim);
            if (r.Disruption != null) Para(box, r.Disruption.Text, 19, r.Disruption.Success ? Palette.Good : Palette.Warn);
            Para(box, "Ekipte zamanı geri sarabilen biri var. Görev bir kez yeniden denenebilir. Bu yetenek vardiya boyunca yalnızca bir kez kullanılabilir.", 20, Palette.Text);

            var row = UiKit.Node("Buttons", box);
            row.Size(height: 64);
            UiKit.HList(row, 16).childForceExpandWidth = true;
            UiKit.Button(row, "GERİ SAR", Palette.Accent, () => game.Rewind(), 22).Size(flexW: 1, height: 64);
            UiKit.Button(row, "SONUCU KABUL ET", Palette.PanelLight, () => game.AcceptFailure(), 20).Size(flexW: 1, height: 64);
        }

        private void ShowDebrief()
        {
            var r = game.LastResult;
            if (r == null) return;
            var box = OpenModal(1100);

            Para(box, r.Success ? "GÖREV BAŞARILI" : "GÖREV BAŞARISIZ", 38, r.Success ? Palette.Good : Palette.Bad, FontStyle.Bold);
            Para(box, $"{r.Mission.Title} · {r.Mission.Location}  ·  Şans %{r.Breakdown.FinalChance}, zar {r.Roll}" + (r.WasRewound ? "  ·  (zaman geri sarıldı)" : ""), 17, Palette.TextDim);
            if (r.Disruption != null)
                Para(box, $"Ani gelişme ({r.Disruption.Handler?.Codename}): {r.Disruption.Text}", 18, r.Disruption.Success ? Palette.Good : Palette.Warn);
            Para(box, r.Text, 20, Palette.Text);

            foreach (var rep in r.Heroes) BuildHeroReport(box, rep);
            foreach (var msg in r.SynergyMessages) Para(box, "UYUM: " + msg, 17, Palette.Info, FontStyle.Bold);

            UiKit.Button(box, r.Mission.IsFinal ? "VARDİYAYI BİTİR" : "SONRAKİ ÇAĞRI", Palette.Accent, () => game.Continue(), 22).Size(height: 60);
        }

        private void BuildHeroReport(Transform parent, HeroReport rep)
        {
            var hero = rep.Hero;
            var row = UiKit.Panel("Report_" + hero.Id, parent, Palette.PanelLight);
            row.Size(height: 84);
            UiKit.HList(row, 14, 8);
            var frame = UiKit.Panel("Portrait", row.transform, Palette.Hex(hero.ColorHex));
            frame.Size(54, 68);
            UiKit.FillPortrait(frame.rectTransform, PortraitProvider.KeyFor(hero), hero.Codename.Substring(0, 1), 2, 54f / 68f);

            var col = UiKit.Node("Col", row.transform);
            col.Size(flexW: 1);
            UiKit.VList(col, 2);
            string level = rep.LevelsGained > 0 ? UiKit.Colorize($"  SEVİYE ATLADI! (Sv {hero.Level})", Palette.Good) : $"  Sv {hero.Level}";
            UiKit.Label(col, $"<b>{hero.Codename}</b>  +{rep.XpGained} XP{level}", 19, Palette.Text).Size(height: 24);
            string cond = rep.Injured
                ? UiKit.Colorize("YARALANDI", Palette.Bad) + $" ({DispatchGame.InjuryMissions} çağrı dışarıda)"
                : UiKit.Colorize(Labels.Condition(rep.NewCondition), Labels.ConditionColor(rep.NewCondition));
            string super = rep.BecameSuper ? "   ·   " + UiKit.Colorize($"SÜPER MOD: {hero.SuperName}!", SuperColor)
                         : rep.LostSuper ? "   ·   " + UiKit.Colorize("Süper mod sona erdi", Palette.TextDim)
                         : $"   ·   Seri {hero.SuccessStreak}/{Hero.SuperStreak}";
            UiKit.Label(col, $"{cond}   ·   Stres +{rep.StressGained} ({hero.Stress}/100){super}", 15, Palette.TextDim).Size(height: 20);

            if (hero.UnspentPoints > 0)
            {
                var pts = UiKit.Node("Points", col);
                pts.Size(height: 26);
                UiKit.HList(pts, 6);
                UiKit.Label(pts, $"{hero.UnspentPoints} puan:", 14, Palette.Good, TextAnchor.MiddleLeft, FontStyle.Bold).Size(70, 26);
                foreach (var s in StatBlock.All)
                {
                    var stat = s;
                    var c = Labels.StatColor(s);
                    var b = UiKit.Button(pts, $"+{Labels.Short(s)} {hero.BaseStats[s]}", new Color(c.r, c.g, c.b, 0.3f),
                        () => { game.SpendPoint(hero, stat); ShowDebrief(); }, 13);
                    b.Size(90, 26);
                    b.interactable = hero.CanSpendPointOn(s);
                }
            }
        }

        private void ShowPoints(Hero hero)
        {
            var box = OpenModal(820);
            Para(box, $"{hero.Codename}  ·  Sv {hero.Level}", 32, Palette.Hex(hero.ColorHex), FontStyle.Bold);
            Para(box, $"Harcanacak puan: {hero.UnspentPoints}. Bir özelliği seç (en fazla {StatBlock.Max}).", 17, Palette.TextDim);
            foreach (var s in StatBlock.All)
            {
                var stat = s;
                var c = Labels.StatColor(s);
                var b = UiKit.Button(box, $"{Labels.Long(s)}   {hero.BaseStats[s]}  →  {hero.BaseStats[s] + 1}", new Color(c.r, c.g, c.b, 0.3f),
                    () =>
                    {
                        game.SpendPoint(hero, stat);
                        if (hero.UnspentPoints > 0) ShowPoints(hero);
                        else { CloseModal(); RefreshDetail(); }
                    }, 19);
                b.Size(height: 50);
                b.interactable = hero.CanSpendPointOn(s);
            }
            UiKit.Button(box, "KAPAT", Palette.PanelLight, () => { CloseModal(); RefreshDetail(); }, 19).Size(height: 50);
        }

        private void ShowEnding()
        {
            var box = OpenModal(1000);
            string title;
            Color color;
            switch (game.Ending)
            {
                case CampaignEnding.Good: title = "ŞEHİR GÜVENDE"; color = Palette.Good; break;
                case CampaignEnding.Mixed: title = "AĞIR BEDELLİ ZAFER"; color = Palette.Warn; break;
                default: title = "KARANLIK GECE"; color = Palette.Bad; break;
            }
            Para(box, "VARDİYA SONU", 17, Palette.Accent, FontStyle.Bold);
            Para(box, title, 46, color, FontStyle.Bold);
            Para(box, game.EndingText, 21, Palette.Text);
            Para(box, $"Başarılı çağrılar: {game.Successes}/{game.MissionCount}", 19, Palette.TextDim);
            string results = string.Join("\n", game.Completed.Select((r, i) =>
                $"{i + 1}. {r.Mission.Title} ({r.Mission.Location}): " + (r.Success ? UiKit.Colorize("Başarılı", Palette.Good) : UiKit.Colorize("Başarısız", Palette.Bad))));
            Para(box, results, 17, Palette.Text);
            UiKit.Button(box, "YENİ VARDİYA", Palette.Accent, NewGame, 22).Size(height: 60);
        }
    }
}

