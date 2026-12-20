using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
namespace Nobet.UnityAdapter.UI
{
    public static class L10n
    {
        [Serializable] private class Entry { public string tr="",en=""; }
        [Serializable] private class Catalog { public Entry[] entries=Array.Empty<Entry>(); }
        private static Dictionary<string,string> entries;
        private static KeyValuePair<string,string>[] fragments;
        public static bool English => PlayerPrefs.GetString("nightshift.language","en")!="tr";
        public static int Revision {get;private set;}
        public static void SetLanguage(bool english){PlayerPrefs.SetString("nightshift.language",english?"en":"tr");PlayerPrefs.Save();Revision++;}
        public static string Text(string source){
            if(string.IsNullOrEmpty(source) || !English)return source;
            if(entries==null){
                entries=new Dictionary<string,string>();
                var asset=Resources.Load<TextAsset>("Content/localization");
                if(asset!=null)foreach(var entry in JsonUtility.FromJson<Catalog>(asset.text).entries){
                    entries[entry.tr]=entry.en;
                    entries[entry.tr.ToUpper(new CultureInfo("tr-TR"))]=entry.en.ToUpperInvariant();
                }
                fragments=entries.OrderByDescending(e=>e.Key.Length).ToArray();
            }
            string direct;if(entries.TryGetValue(source,out direct))return Regex.Replace(direct,@"%(\d+)","$1%");
            // Replace translations once using source spans, so English output is never
            // fed back through Turkish fragment matching (e.g. name fragments).
            var output=new System.Text.StringBuilder();
            for(int i=0;i<source.Length;){
                bool found=false;
                foreach(var pair in fragments){
                    if(pair.Key.Length>source.Length-i)continue;
                    if(string.CompareOrdinal(source,i,pair.Key,0,pair.Key.Length)!=0)continue;
                    if(pair.Key.Length<3 && (i>0 && char.IsLetter(source[i-1]) || i+pair.Key.Length<source.Length && char.IsLetter(source[i+pair.Key.Length])))continue;
                    output.Append(pair.Value);i+=pair.Key.Length;found=true;break;
                }
                if(!found)output.Append(source[i++]);
            }
            return Regex.Replace(output.ToString(),@"%(\d+)","$1%");
        }
    }
    public sealed class LocalizedLabel : MonoBehaviour
    {
        private Text target;private string original,last;private int revision=-1;private bool initial;
        public void Bind(string source){target=GetComponent<Text>();original=source;Apply();}
        public void BindInitial(string source){initial=true;Bind(source);}
        private void Apply(){last=L10n.Text(original);if(initial && !string.IsNullOrEmpty(last))last=last.Substring(0,1);target.text=last;revision=L10n.Revision;}
        private void LateUpdate(){
            if(target==null)return;
            if(target.text!=last){original=target.text;Apply();}
            else if(revision!=L10n.Revision)Apply();
        }
    }
}
