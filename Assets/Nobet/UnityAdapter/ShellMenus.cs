using System;
using System.Linq;
using Nobet.Core.Dispatching;
using Nobet.UnityAdapter.UI;
using UnityEngine;
using UnityEngine.UI;
namespace Nobet.UnityAdapter
{
    public sealed partial class DispatchController
    {
        private RectTransform mainMenu,settingsLayer,gearHost;
        private bool inMainMenu=true,settingsOpen,restoring,optionsOpen;
        private float previousTimeScale=1;
        private GameCheckpoint availableCheckpoint;
        private string saveError;

        private void BuildMenus(){
            mainMenu=UiKit.Node("MainMenu",root).Stretch();
            gearHost=UiKit.Node("SettingsGear",root);
            gearHost.anchorMin=gearHost.anchorMax=gearHost.pivot=new Vector2(1,0);
            gearHost.sizeDelta=new Vector2(44,44);gearHost.anchoredPosition=new Vector2(-24,20);
            var glyph=gearHost.gameObject.AddComponent<GearGlyph>();glyph.color=Palette.TextDim;
            var button=gearHost.gameObject.AddComponent<Button>();button.targetGraphic=glyph;button.onClick.AddListener(OpenSettings);
            settingsLayer=UiKit.Node("SettingsLayer",root).Stretch();settingsLayer.gameObject.SetActive(false);
        }
        private Button MenuButton(Transform parent,string text,UnityEngine.Events.UnityAction action,bool feathered=false){
            var button=UiKit.Button(parent,text,new Color(.08f,.09f,.09f,feathered?.50f:.70f),action,24);
            button.Size(380,60);
            foreach(var effect in button.GetComponents<BaseMeshEffect>())effect.enabled=false;
            if(feathered)button.gameObject.AddComponent<FeatherPortrait>();
            else {
                var border=UiKit.Node("ClippedFrame",button.transform).Stretch().gameObject.AddComponent<MenuFrame>();
                border.color=Palette.Border;border.raycastTarget=false;
            }
            return button;
        }
        private void ShowMainMenu(){
            ShowMainMenuWithArt(PlayerPrefs.GetString("nightshift.ending","start"));
        }
        private void ShowMainMenuWithArt(string ending){
            CloseSettings();StopAllCoroutines();travelling=false;inMainMenu=true;selectedHero=null;callPanelOpen=false;
            UiKit.Clear(travelLayer);UiKit.Clear(modalLayer);detailLayer.gameObject.SetActive(false);callPanel.gameObject.SetActive(false);
            cardStrip.gameObject.SetActive(false);gearHost.gameObject.SetActive(false);
            mainMenu.gameObject.SetActive(true);UiKit.Clear(mainMenu);
            var bg=UiKit.Panel("MenuBackdrop",mainMenu,new Color(.06f,.07f,.075f,.96f));bg.rectTransform.Stretch();
            var art=Resources.Load<Texture2D>("Menu/"+ending);
            if(art!=null){var image=UiKit.Node("MenuArt",bg.transform).Stretch().gameObject.AddComponent<RawImage>();image.texture=art;
                var fitter=image.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fitter.aspectRatio=art.width/(float)art.height;
                var veil=UiKit.Panel("MenuVeil",mainMenu,new Color(0,0,0,.32f));veil.rectTransform.Stretch();}
            var options=UiKit.Node("MainOptions",mainMenu);
            options.anchorMin=options.anchorMax=options.pivot=new Vector2(0,1);
            options.anchoredPosition=new Vector2(16,-16);
            options.sizeDelta=new Vector2(320,276);
            UiKit.VList(options,12,align:TextAnchor.UpperLeft);
            availableCheckpoint=null;
            GameCheckpoint saved;
            if(CheckpointStore.TryLoad(out saved,ValidateCheckpoint))availableCheckpoint=saved;
            MenuButton(options,"Oyuna Başla",()=>ConfirmNewGame(),true);
            MenuButton(options,"Devam Et",ContinueSaved,true).interactable=availableCheckpoint!=null && !string.IsNullOrEmpty(availableCheckpoint.nextMission);
            MenuButton(options,"Ayarlar",OpenSettings,true);
            MenuButton(options,"Oyundan Çık",QuitGame,true);
        }
        private bool ValidateCheckpoint(GameCheckpoint saved){
            try{var validation=DispatchGame.FromContent(ContentLoader.LoadCampaign(),ContentLoader.LoadHeroes());validation.RestoreCheckpoint(saved);return true;}
            catch(Exception e){Debug.LogWarning("[Night Shift] Invalid checkpoint: "+e.Message);return false;}
        }
        private void EnterGame(){inMainMenu=false;mainMenu.gameObject.SetActive(false);cardStrip.gameObject.SetActive(true);gearHost.gameObject.SetActive(true);}
        private void ContinueSaved(){
            if(availableCheckpoint==null)return;
            CloseSettings();EnterGame();CreateGame();restoring=true;
            try{game.RestoreCheckpoint(availableCheckpoint);}
            catch(Exception e){Debug.LogWarning(e);ShowMainMenu();ShowNotice("Kayıt okunamadı. Yeni oyun başlatabilir veya yedek kaydı deneyebilirsin.");}
            finally{restoring=false;}
        }
        private void ConfirmNewGame(){
            GameCheckpoint saved;
            if(game!=null && game.Phase!=GamePhase.NotStarted || CheckpointStore.TryLoad(out saved)){
                OpenSettingsFrame("Yeni oyun mevcut kaydın yerini alacak. Devam etmek istiyor musun?",out var box);
                MenuButton(box,"Evet, Başlat",()=>{CloseSettings();PlayerPrefs.SetString("nightshift.ending","start");PlayerPrefs.Save();EnterGame();NewGame();});
                MenuButton(box,"İptal",CloseSettings);
            }else{PlayerPrefs.SetString("nightshift.ending","start");PlayerPrefs.Save();EnterGame();NewGame();}
        }
        private void OpenSettingsFrame(string heading,out RectTransform box){
            if(!settingsOpen){previousTimeScale=Time.timeScale;Time.timeScale=0;settingsOpen=true;modalLayer.gameObject.SetActive(false);}
            settingsLayer.gameObject.SetActive(true);UiKit.Clear(settingsLayer);
            var dim=UiKit.Panel("SettingsDim",settingsLayer,Palette.Overlay);dim.rectTransform.Stretch();
            var panel=UiKit.Glass("SettingsBox",settingsLayer,Palette.PanelSolid);box=panel.rectTransform;
            box.anchorMin=box.anchorMax=box.pivot=new Vector2(.5f,.5f);box.sizeDelta=new Vector2(480,0);
            UiKit.VList(panel,12,30).childForceExpandWidth=true;
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            UiKit.Label(box,heading,25,Palette.Text,TextAnchor.MiddleCenter,FontStyle.Bold).Size(height:heading.Length>40?110:48);
        }
        private void OpenSettings(){
            if(inMainMenu){OpenOptions();return;}
            optionsOpen=false;
            OpenSettingsFrame("Ayarlar",out var box);
            MenuButton(box,"Seçenekler",OpenOptions);
            MenuButton(box,"Yeniden Başlat",ConfirmNewGame);
            MenuButton(box,"Ana Menüye Dön",ShowMainMenu);
            MenuButton(box,"Oyundan Çık",QuitGame);
            MenuButton(box,"Geri",CloseSettings);
        }
        private void OpenOptions(){
            optionsOpen=true;
            OpenSettingsFrame("Seçenekler",out var box);
            UiKit.Label(box,"Dil",17,Palette.TextDim,TextAnchor.MiddleCenter).Size(height:24);
            MenuButton(box,(L10n.English?"● ":"")+"İngilizce",()=>{L10n.SetLanguage(true);RefreshLocalizedLayout();OpenOptions();});
            MenuButton(box,(!L10n.English?"● ":"")+"Türkçe",()=>{L10n.SetLanguage(false);RefreshLocalizedLayout();OpenOptions();});
            MenuButton(box,"Geri",OptionsBack);
        }
        private void OptionsBack(){if(inMainMenu)CloseSettings();else OpenSettings();}
        private void RefreshLocalizedLayout(){
            if(!inMainMenu && game!=null && !travelling)RefreshAll();
        }
        private void CloseSettings(){
            if(settingsOpen){Time.timeScale=previousTimeScale;settingsOpen=false;}optionsOpen=false;
            if(settingsLayer!=null)settingsLayer.gameObject.SetActive(false);
            if(modalLayer!=null)modalLayer.gameObject.SetActive(true);
        }
        private void ShowNotice(string text){OpenSettingsFrame(text,out var box);MenuButton(box,"Geri",CloseSettings);}
        private void SaveCheckpoint(){
            if(restoring || game==null || inMainMenu)return;
            if(game.Phase!=GamePhase.Debrief && game.Phase!=GamePhase.Planning && game.Phase!=GamePhase.CampaignEnd)return;
            if(game.LastResult!=null && string.IsNullOrEmpty(game.LastResult.Mission.NextId)){
                var ending=game.LastResult.Success?(game.Successes>=game.MissionCount-1?"ending_good":"ending_mixed"):"ending_bad";
                PlayerPrefs.SetString("nightshift.ending",ending);PlayerPrefs.Save();
            }
            if(!CheckpointStore.Save(game.CaptureCheckpoint()))saveError="Kayıt yazılamadı. Disk alanını ve klasör izinlerini kontrol et.";
        }
        private void OnMissionCheckpoint(MissionResult result){SaveCheckpoint();}
        private void OnTeamUpdate(){RefreshAll();if(game.Phase==GamePhase.Debrief)SaveCheckpoint();}
        private void QuitGame(){
            // Checkpoints are already written at boundaries; never replace one with a
            // half-finished mission when the application quits or returns to the menu.
            PlayerPrefs.Save();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit();
            #endif
        }
        private void OnApplicationQuit(){PlayerPrefs.Save();}
    }
}
