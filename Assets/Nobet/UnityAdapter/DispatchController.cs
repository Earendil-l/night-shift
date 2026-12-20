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
    public sealed partial class DispatchController : MonoBehaviour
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
        private Text topClock;
        private Text topCoffee;

        private Hero selectedHero;
        private bool callPanelOpen = false;

        private bool travelling;

        private void Start()
        {
            BuildShell();
            BuildMenus();
            ShowMainMenu();
        }

        private void Update()
        {
            if(saveError!=null && !settingsOpen){var message=saveError;saveError=null;ShowNotice(message);}
            if(Input.GetKeyDown(KeyCode.Escape)){
                if(settingsOpen){if(optionsOpen)OptionsBack();else CloseSettings();}
                else if(!inMainMenu && selectedHero!=null)SelectHero(null);
                else OpenSettings();
            }
        }

        // ================================================================== setup

        private void NewGame()
        {
            CloseSettings();StopAllCoroutines();travelling=false;
            UiKit.Clear(modalLayer);CreateGame();game.Start();ShowIntro();
        }

        private void CreateGame()
        {
            var roster = ContentLoader.LoadHeroes();
            var campaign = ContentLoader.LoadCampaign();
            if (roster == null || campaign == null) return;

            if (game != null)
            {
                game.PhaseChanged -= OnPhaseChanged;
                game.TeamChanged -= OnTeamUpdate;
                game.MissionResolved -= OnMissionCheckpoint;
            }

            game = DispatchGame.FromContent(campaign, roster);
            game.PhaseChanged += OnPhaseChanged;
            game.TeamChanged += OnTeamUpdate;
            game.MissionResolved += OnMissionCheckpoint;

            selectedHero = null;
            callPanelOpen = false;
            UiKit.Clear(travelLayer);
            animatedDebrief=null;
            RefreshAll();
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
            call.color = Color.clear;
            foreach (var effect in call.GetComponents<BaseMeshEffect>()) effect.enabled = false;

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
            var hud = UiKit.Node("CornerHUD", root);
            hud.anchorMin = hud.anchorMax = hud.pivot = Vector2.zero;
            hud.anchoredPosition = new Vector2(22, 18);
            hud.sizeDelta = new Vector2(205, 44);
            UiKit.HList(hud, 10);
            topClock = UiKit.Label(hud, "", 22, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            topClock.Size(90,44);
            var cup = UiKit.Node("CoffeeCup", hud);
            cup.Size(34,40);
            cup.gameObject.AddComponent<CoffeeGlyph>().raycastTarget = false;
            topCoffee = UiKit.Label(hud, "", 21, Palette.Warn, TextAnchor.MiddleLeft, FontStyle.Bold);
            topCoffee.Size(55,44);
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
            if(phase==GamePhase.Planning)SaveCheckpoint();
            switch (phase)
            {
                case GamePhase.Disruption: ShowDisruption(); break;
                case GamePhase.RewindOffer: ShowRewindOffer(); break;
                case GamePhase.Debrief: ShowDebrief(); break;
                case GamePhase.CampaignEnd:
                    PlayerPrefs.SetString("nightshift.ending",game.Ending==CampaignEnding.Good?"ending_good":game.Ending==CampaignEnding.Mixed?"ending_mixed":"ending_bad");PlayerPrefs.Save();
                    SaveCheckpoint();ShowEnding();break;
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
            int minutes = game.StartHour * 60 + Mathf.Max(0, game.MissionNumber - 1) * 70;
            topClock.text = $"{(minutes / 60) % 24:00}:{minutes % 60:00}";
            topCoffee.text = $"×{game.Coffee.Remaining}";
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
            var measure=new TextGenerationSettings { font=UiKit.Font,fontSize=15,fontStyle=FontStyle.Bold,
                richText=true,scaleFactor=1,lineSpacing=1,generateOutOfBounds=true };
            var generator=new TextGenerator();
            float titleWidth=generator.GetPreferredWidth(L10n.Text(m.Title.ToUpper(Tr)),measure);
            measure.fontSize=12;measure.fontStyle=FontStyle.Normal;
            float locationWidth=generator.GetPreferredWidth(L10n.Text(m.Location),measure);
            tag.rectTransform.sizeDelta=new Vector2(Mathf.Max(titleWidth,locationWidth)+26,46);
            var hover=core.gameObject.AddComponent<CallMarkerHover>();hover.Tooltip=tag.gameObject;
            tag.gameObject.SetActive(false);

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

            callPanel.anchorMin = callPanel.anchorMax = new Vector2(.5f,.5f);
            callPanel.pivot = new Vector2(.5f,.5f);
            callPanel.sizeDelta = new Vector2(940f, 540f);
            callPanel.anchoredPosition = new Vector2(0, 110f);
            var storyBox = UiKit.Glass("MissionStory",callContent,Palette.PanelSolid);
            storyBox.rectTransform.anchorMin = new Vector2(0,1);
            storyBox.rectTransform.anchorMax = new Vector2(.5f,1);
            storyBox.rectTransform.pivot = new Vector2(.5f,1);
            storyBox.rectTransform.offsetMin = new Vector2(0,-280);
            storyBox.rectTransform.offsetMax = new Vector2(-3,0);
            var storyViewport = UiKit.Node("StoryViewport",storyBox.transform).Stretch(18,14,18,14);
            storyViewport.gameObject.AddComponent<RectMask2D>();
            var scroll = storyViewport.gameObject.AddComponent<ScrollRect>();
            storyViewport.gameObject.AddComponent<Image>().color=Color.clear;
            scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=22;
            var story = UiKit.Node("Story",storyViewport);
            story.anchorMin=new Vector2(0,1);story.anchorMax=Vector2.one;story.pivot=new Vector2(.5f,1);
            story.offsetMin=story.offsetMax=Vector2.zero;
            UiKit.VList(story,6);
            story.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport=storyViewport;scroll.content=story;
            var radarBox = UiKit.Glass("RequirementsBox",callContent,Palette.PanelSolid);
            radarBox.rectTransform.anchorMin = new Vector2(.5f,1);
            radarBox.rectTransform.anchorMax = new Vector2(1,1);
            radarBox.rectTransform.offsetMin = new Vector2(3,-280);
            radarBox.rectTransform.offsetMax = Vector2.zero;
            var requirements = UiKit.Node("Requirements",radarBox.transform).Stretch(18,12,18,12);
            UiKit.VList(requirements,4);
            int capacity = Mathf.Clamp(m.Slots,1,5);
            float teamWidth = capacity*112+24;
            var teamBox = UiKit.Glass("TeamSelectionBox",callContent,Palette.PanelSolid);
            teamBox.rectTransform.anchorMin=teamBox.rectTransform.anchorMax=new Vector2(.5f,1);
            teamBox.rectTransform.pivot=new Vector2(.5f,1);
            teamBox.rectTransform.sizeDelta=new Vector2(teamWidth,180);
            teamBox.rectTransform.anchoredPosition=new Vector2(0,-286);
            var teamContent=UiKit.Node("TeamContent",teamBox.transform).Stretch(14,10,14,10);
            UiKit.VList(teamContent,6);

            var head = UiKit.Node("Head", story);
            head.Size(height: 22);
            UiKit.HList(head, 8);
            UiKit.Label(head, $"AKTİF ÇAĞRI  ·  {game.MissionNumber}/{game.MissionCount}", 14, Palette.Accent, TextAnchor.MiddleLeft, FontStyle.Bold).Size(flexW: 1, height: 22);
            UiKit.Button(head, "×", Palette.PanelLight, () => { callPanelOpen = false; RefreshCallPanel(); }, 16).Size(30, 22);

            UiKit.Label(story, m.Title, 30, Palette.Text, TextAnchor.UpperLeft, FontStyle.Bold).Size(height: 36);
            UiKit.Label(story, m.Location, 15, Palette.TextDim).Size(height: 22);
            UiKit.Label(story, m.Briefing, 15, Palette.Text);
            foreach (var note in m.BriefingNotes) UiKit.Label(story, "» " + note, 13, Palette.Warn);

            var preview = game.PreviewChance();
            UiKit.Label(requirements, "EKİP / GEREKSİNİM", 12, Palette.TextDim, TextAnchor.LowerLeft, FontStyle.Bold).Size(height: 18);
            var radarHost = UiKit.Node("TeamRadarHost", requirements);
            radarHost.Size(height: 185, flexW: 1);
            var chart = UiKit.Node("TeamRadar", radarHost);
            chart.anchorMin = chart.anchorMax = new Vector2(.5f,.5f);
            chart.sizeDelta = new Vector2(320,185);
            var radar = chart.gameObject.AddComponent<StatRadar>();
            var axes = new[] { StatType.Force, StatType.Speed, StatType.Charisma, StatType.Intellect, StatType.Grit };
            radar.SetValues(axes.Select(stat => (float)preview.TeamStats[stat]).ToArray());
            radar.SetRequirements(axes.Select(stat => (float)m.Requirements[stat]).ToArray());
            for(int i=0;i<axes.Length;i++){
                var direction=StatRadar.Axis(i);
                var text=UiKit.Label(chart,Labels.Long(axes[i]),14,Palette.Text,TextAnchor.MiddleCenter);
                text.rectTransform.anchorMin=text.rectTransform.anchorMax=new Vector2(.5f,.5f);
                text.rectTransform.sizeDelta=new Vector2(135,24);
                text.rectTransform.anchoredPosition=new Vector2(direction.x*145,direction.y*80);
            }


            UiKit.Label(teamContent, $"EKİP  {game.Team.Count}/{m.Slots}", 12, Palette.TextDim, TextAnchor.LowerLeft, FontStyle.Bold).Size(height: 18);
            var slots = UiKit.Node("Slots", teamContent);
            slots.Size(height: 130);
            UiKit.HList(slots, 10, 0, TextAnchor.MiddleCenter);
            for (int i = 0; i < m.Slots; i++)
            {
                if (i < game.Team.Count)
                {
                    var hero = game.Team[i];
                    var frame = UiKit.Panel("Slot", slots, Palette.Hex(hero.ColorHex));
                    frame.Size(100, 130);
                    UiKit.FillPortrait(frame.rectTransform, PortraitProvider.KeyFor(hero), L10n.Text(hero.Codename).Substring(0, 1), 2, 100f / 130f);
                    var b = frame.gameObject.AddComponent<Button>();
                    b.targetGraphic = frame;
                    b.onClick.AddListener(() => game.ToggleHero(hero));
                }
                else
                {
                    var empty = UiKit.Panel("Empty", slots, Palette.PanelLight);
                    empty.Size(100, 130);
                    UiKit.Label(empty.transform, "+", 22, Palette.TextDim, TextAnchor.MiddleCenter).rectTransform.Stretch();
                }
            }

            // Fail-safe: nobody can be sent.
            if (game.NoOneAvailable)
            {
                string hint = game.Coffee.Remaining > 0 && game.Heroes.Any(h => game.CanUseCoffee(h))
                    ? "Gönderilebilecek kimse yok. Dinlenen birine kahve verebilir ya da herkesi zorunlu mesaiye çağırabilirsin."
                    : "Gönderilebilecek kimse yok.";
                UiKit.Label(story, hint, 12, Palette.Warn).Size(height:40);
                var fallback = UiKit.Node("Fallback", story);
                fallback.Size(height: 40);
                UiKit.HList(fallback, 10).childForceExpandWidth = true;
                if (game.CanRecallResting)
                    UiKit.Button(fallback, $"ZORUNLU MESAİ  (+{DispatchGame.RecallStress} stres)", Palette.AccentDark, () => game.RecallResting(), 15).Size(flexW: 1, height: 40);
                if (game.CanForfeit)
                    UiKit.Button(fallback, "ÇAĞRIYI KAÇIR", Palette.AccentDark, () => game.Forfeit(), 15).Size(flexW: 1, height: 40);
            }



            var metrics = UiKit.Node("RadarMetrics", radarBox.transform);
            metrics.anchorMin = new Vector2(0,0); metrics.anchorMax = new Vector2(1,0);
            metrics.pivot = new Vector2(.5f,0); metrics.sizeDelta = new Vector2(-32,58);
            metrics.anchoredPosition = new Vector2(0,10);
            bool any = game.Team.Count > 0;
            var chanceColor = preview.FinalChance >= 75 ? Palette.Good : preview.FinalChance >= 45 ? Palette.Warn : Palette.Bad;
            var chanceLabel = UiKit.Label(metrics, any ? $"%{preview.FinalChance}" : "%–", 26, any ? chanceColor : Palette.Stroke, TextAnchor.MiddleLeft, FontStyle.Bold);
            chanceLabel.rectTransform.anchorMin=chanceLabel.rectTransform.anchorMax=Vector2.zero;
            chanceLabel.rectTransform.pivot=Vector2.zero;
            chanceLabel.rectTransform.sizeDelta=new Vector2(130,54);
            chanceLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            chanceLabel.verticalOverflow = VerticalWrapMode.Truncate;
            string detail = any
                ? $"Kapsama %{preview.CoveragePercent}" + (preview.SynergyBonus > 0 ? $"\nUyum +%{preview.SynergyBonus}" : "") + $"\nTavan %{preview.Cap}"
                : "Başarı şansı";
            if (m.HasDisruption) detail += "\n" + UiKit.Colorize("Ani gelişme var", Palette.Warn);
            var details=UiKit.Label(metrics,detail,12,Palette.TextDim,TextAnchor.LowerRight);
            details.rectTransform.anchorMin=new Vector2(.38f,0);details.rectTransform.anchorMax=Vector2.one;
            details.rectTransform.offsetMin=details.rectTransform.offsetMax=Vector2.zero;
            var bottom=UiKit.Node("SendRow",callContent);
            bottom.anchorMin=bottom.anchorMax=new Vector2(.5f,1);bottom.pivot=new Vector2(.5f,1);
            bottom.sizeDelta=new Vector2(120,38);bottom.anchoredPosition=new Vector2(0,-472);
            var go=UiKit.Button(bottom,"GÖNDER",Palette.Accent,DispatchWithTravel,17);
            go.GetComponent<RectTransform>().Stretch();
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
                var initial=UiKit.Label(dot.transform, "", 13, Palette.Background, TextAnchor.MiddleCenter, FontStyle.Bold);
                initial.GetComponent<LocalizedLabel>().BindInitial(hero.Codename);
                initial.rectTransform.Stretch();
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
            Para(box, "Nasıl oynanır: Haritadaki çağrı işaretine tıkla. Çağrı paneli açıkken alttaki kartlardan ekip kur; seçilen üye portresine tıklayarak ekipten çıkar. Hazır olduğunda GÖNDER'e bas. Mavi radar görev gereksinimini, altın alan ekip gücünü gösterir. " +
                      "Normal kart olağan hâlidir. Görevden dönen karakter bir çağrı dinlenir; başarısız görevden dönen yaralanır ve iki çağrı kullanılamaz. Art arda üç başarılı görev süper modu açar: ek güçler ve süper kart devreye girer; ilk başarısızlığa kadar sürer. Hayalet fiziksel olarak yaralanmaz; başarısızlık sonrası bir çağrı moralini toplar. Süper Nova yaralanmaz; süper mod dışında iki çağrı enerji yeniler. Bazı karakterlerin yetenekleri dinlenmeyi değiştirebilir. " +
                      "Sonuç ekranında kartın üzerine gelerek XP, stres ve durumunu gör. Çağrı paneli kapalıyken kartlara tıklayarak personel dosyasını açabilirsin.",17,Palette.TextDim);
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

        private MissionResult animatedDebrief;

        private void ShowDebrief()
        {
            var r = game.LastResult;
            if (r == null) return;
            CloseModal();
            detailLayer.gameObject.SetActive(false);
            var overlay = UiKit.Panel("ResultOverlay", modalLayer, Palette.Overlay);
            overlay.rectTransform.Stretch();
            var layout = UiKit.Node("ResultLayout", overlay.transform);
            layout.anchorMin = layout.anchorMax = layout.pivot = new Vector2(.5f,.5f);
            layout.sizeDelta = new Vector2(1000,690);

            var story = UiKit.Glass("OutcomeStory",layout,Palette.PanelSolid).rectTransform;
            story.anchorMin = new Vector2(0,1); story.anchorMax = new Vector2(.5f,1);
            story.offsetMin = new Vector2(0,-280); story.offsetMax = new Vector2(-3,0);
            var viewport=UiKit.Node("Viewport",story).Stretch(18,16,18,16);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content=UiKit.Node("Content",viewport);
            content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);
            content.sizeDelta=Vector2.zero;
            UiKit.VList(content,9).childForceExpandWidth=true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var scroll=story.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;
            scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            var title=Para(content,"GÖREV SONUÇLANIYOR",28,Palette.TextDim,FontStyle.Bold);
            Para(content,r.Mission.Title+" · "+r.Mission.Location,15,Palette.TextDim);
            var narrative=UiKit.Node("Narrative",content);UiKit.VList(narrative,8).childForceExpandWidth=true;
            if(r.WasRewound) Para(narrative,"Zaman geri sarıldı.",14,Palette.Info);
            if(r.Disruption!=null) Para(narrative,$"Ani gelişme ({r.Disruption.Handler?.Codename}): {r.Disruption.Text}",16,r.Disruption.Success?Palette.Good:Palette.Warn);
            Para(narrative,r.Text,17,Palette.Text);
            foreach(var msg in r.SynergyMessages) Para(narrative,"UYUM: "+msg,14,Palette.Info);
            var narrativeGroup=narrative.gameObject.AddComponent<CanvasGroup>();

            var chartBox=UiKit.Glass("OutcomeChart",layout,Palette.PanelSolid).rectTransform;
            chartBox.anchorMin=new Vector2(.5f,1);chartBox.anchorMax=Vector2.one;
            chartBox.offsetMin=new Vector2(3,-280);chartBox.offsetMax=Vector2.zero;
            var heading=UiKit.Label(chartBox,"EKİP / GEREKSİNİM",14,Palette.TextDim,TextAnchor.UpperLeft,FontStyle.Bold);
            heading.rectTransform.Stretch(18,16,18,242);
            var chartHost=UiKit.Node("ChancePentagon",chartBox).Stretch(55,35,55,40);
            var chart=chartHost.gameObject.AddComponent<OutcomePuck>();
            var resultAxes=new[]{StatType.Force,StatType.Speed,StatType.Charisma,StatType.Intellect,StatType.Grit};
            chart.SetStats(resultAxes.Select(stat=>(float)r.Breakdown.TeamStats[stat]).ToArray(),
                resultAxes.Select(stat=>(float)r.Mission.Requirements[stat]).ToArray());
            for(int i=0;i<5;i++){
                var axis=StatRadar.Axis(i);
                var label=UiKit.Label(chartHost,Labels.Long(resultAxes[i]),12,Palette.Text,TextAnchor.MiddleCenter);
                label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(.5f,.5f);
                label.rectTransform.sizeDelta=new Vector2(110,20);
                label.rectTransform.anchoredPosition=new Vector2(axis.x*140,axis.y*88);
            }
            var chance=UiKit.Label(chartBox,$"Şans %{r.Breakdown.FinalChance}",18,Palette.Good,TextAnchor.LowerLeft,FontStyle.Bold);
            chance.rectTransform.Stretch(18,240,245,14);
            var roll=UiKit.Label(chartBox,"Zar …",16,Palette.TextDim,TextAnchor.LowerRight);
            roll.rectTransform.Stretch(245,240,18,14);

            int count=r.Heroes.Count;
            var team=UiKit.Glass("ResultTeam",layout,Palette.PanelSolid).rectTransform;
            team.anchorMin=team.anchorMax=team.pivot=new Vector2(.5f,1);
            team.sizeDelta=new Vector2(Mathf.Max(220,count*188+Mathf.Max(0,count-1)*10+28),348);
            team.anchoredPosition=new Vector2(0,-286);
            var cards=UiKit.Node("ResultCards",team).Stretch(14,14,14,14);
            UiKit.HList(cards,10,0,TextAnchor.MiddleCenter);
            foreach(var report in r.Heroes) BuildResultCard(cards,report);
            if(count==0) UiKit.Label(cards,"Ekip gönderilmedi.",16,Palette.TextDim,TextAnchor.MiddleCenter);
            var teamGroup=team.gameObject.AddComponent<CanvasGroup>();
            var finish=UiKit.Button(layout,"GÖREVİ BİTİR",Palette.Accent,()=>game.Continue(),19);
            var finishRect=finish.GetComponent<RectTransform>();
            finishRect.anchorMin=finishRect.anchorMax=finishRect.pivot=new Vector2(.5f,1);
            finishRect.sizeDelta=new Vector2(190,44);finishRect.anchoredPosition=new Vector2(0,-642);
            bool replay=animatedDebrief!=r;
            narrativeGroup.alpha=teamGroup.alpha=replay?0:1;
            teamGroup.blocksRaycasts=!replay;finish.interactable=!replay;
            chart.Begin(r.Breakdown.FinalChance,r.Roll,r.Success,replay,()=>{
                animatedDebrief=r;
                title.text=r.Success?"GÖREV BAŞARILI":"GÖREV BAŞARISIZ";
                title.color=r.Success?Palette.Good:Palette.Bad;
                roll.text=r.Roll>0?$"Zar {r.Roll}":"Zar atılmadı";
                narrativeGroup.alpha=teamGroup.alpha=1;
                teamGroup.blocksRaycasts=true;finish.interactable=true;
            });
        }

        private void BuildResultCard(Transform parent, HeroReport rep)
        {
            var hero=rep.Hero;
            var slot=UiKit.Panel("Result_"+hero.Id,parent,Color.clear);slot.Size(188,320);
            var surface=UiKit.Node("Surface",slot.transform).Stretch();
            var front=UiKit.Panel("Front",surface,Palette.PanelSolid);front.rectTransform.Stretch();
            UiKit.FillPortrait(front.rectTransform,PortraitProvider.KeyFor(hero),hero.Codename,2,188f/320f);
            var frontGroup=front.gameObject.AddComponent<CanvasGroup>();
            var back=UiKit.Panel("Back",surface,Palette.PanelSolid);back.rectTransform.Stretch();
            var backGroup=back.gameObject.AddComponent<CanvasGroup>();backGroup.alpha=0;backGroup.blocksRaycasts=false;
            var content=UiKit.Node("Details",back.transform).Stretch(10,10,10,10);UiKit.VList(content,5);
            UiKit.Label(content,hero.Codename,17,Palette.Accent,TextAnchor.MiddleCenter,FontStyle.Bold).Size(height:24);
            UiKit.Label(content,$"+{rep.XpGained} XP · Seviye {hero.Level}\nStres +{rep.StressGained} · Toplam {hero.Stress}\n{Labels.Condition(rep.NewCondition)}",14,Palette.Text).Size(height:62);
            UiKit.Label(content,hero.IsSuper ? "SÜPER MOD AKTİF" : $"Başarı serisi {hero.SuccessStreak}/3",13,hero.IsSuper?SuperColor:Palette.TextDim).Size(height:20);
            if(hero.UnspentPoints>0){
                UiKit.Label(content,$"{hero.UnspentPoints} yetenek puanı",13,Palette.Good).Size(height:20);
                foreach(var stat in StatBlock.All){var chosen=stat;
                    var button=UiKit.Button(content,"+ "+Labels.Long(stat),Palette.PanelLight,()=>{game.SpendPoint(hero,chosen);ShowDebrief();},12);
                    button.Size(height:22);button.interactable=hero.CanSpendPointOn(stat);
                }
            }
            var flip=slot.gameObject.AddComponent<ResultCardFlip>();flip.Surface=surface;flip.Front=frontGroup;flip.Back=backGroup;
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
            UiKit.Button(box, "Ana Menüye Dön", Palette.Accent, ShowMainMenu, 22).Size(height: 60);
        }
    }
}
