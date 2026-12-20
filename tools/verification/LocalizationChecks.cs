using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Nobet.UnityAdapter.UI;
// Lightweight host substitutes exercise actual translation logic without launching Unity.
namespace UnityEngine {
    public class MonoBehaviour { public T GetComponent<T>() where T:new()=>new T(); }
    public class TextAsset { public string text; }
    public static class Resources { public static string Root;public static T Load<T>(string name) where T:class => new TextAsset {text=File.ReadAllText(Path.Combine(Root,name+".json"))} as T; }
    public static class JsonUtility { public static T FromJson<T>(string text)=>new JavaScriptSerializer().Deserialize<T>(text); }
    public static class PlayerPrefs {public static int Writes;private static readonly Dictionary<string,string> Data=new Dictionary<string,string>();public static string GetString(string key,string fallback)=>Data.ContainsKey(key)?Data[key]:fallback;public static void SetString(string key,string value){Data[key]=value;}public static void Save(){Writes++;}}
}
namespace UnityEngine.UI { public class Text { public string text; } }
class LocalizationChecks {
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    public static int Main(string[] args){
        UnityEngine.Resources.Root=Path.Combine(args[0],"Assets/Nobet/Resources");
        Check(L10n.English,"First launch must default to English.");
        Check(L10n.Text("Oyuna Başla")=="Start Game","Main menu translation");
        Check(L10n.Text("İlk Çağrı · Marmaray, Sirkeci İstasyonu · Fatih")=="First Call · Marmaray, Sirkeci Station · Fatih","Composite mission translation");
        Check(L10n.Text("Kapsama %100\nTavan %95")=="Coverage 100%\nCap 95%","Percentage formatting");
        Check(L10n.Text("Dinleniyor (2 görev)")=="Resting (2 missions)","Condition translation");
        Check(L10n.Text("<b>GÖREV BAŞARILI</b>")=="<b>MISSION SUCCESSFUL</b>","Rich text translation");
        var turkishNames=new[]{"KARA YILDIZ","DR. BUZ","HAYALET","İBLİS KURT","SÜPER NOVA"};
        var englishNames=new[]{"BLACK STAR","DR. ICE","GHOST","DEMON WOLF","SUPER NOVA"};
        for(int i=0;i<turkishNames.Length;i++)Check(L10n.Text(turkishNames[i])==englishNames[i],"English hero name "+i);
        Check(L10n.Text("Ani gelişme (KARA YILDIZ):")=="Unexpected event (BLACK STAR):","Hero name in mission text");
        L10n.SetLanguage(false);Check(!L10n.English,"Turkish preference");
        Check(L10n.Text("Oyuna Başla")=="Oyuna Başla","Turkish source text preserved");
        for(int i=0;i<turkishNames.Length;i++)Check(L10n.Text(turkishNames[i])==turkishNames[i],"Turkish hero name "+i);
        L10n.SetLanguage(true);Check(L10n.English && UnityEngine.PlayerPrefs.Writes==2,"Language preference persisted through PlayerPrefs.Save");
        Console.WriteLine("20 localization checks passed: default English, TR/EN switching, settings persistence API, story, UI, rich text and percentages.");return 0;
    }
}
