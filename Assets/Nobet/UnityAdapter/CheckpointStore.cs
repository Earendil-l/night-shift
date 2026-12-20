using System;
using System.IO;
using Nobet.Core.Dispatching;
using UnityEngine;
namespace Nobet.UnityAdapter
{
    public static class CheckpointStore
    {
        public static string FilePath => Path.Combine(
            Array.IndexOf(Environment.GetCommandLineArgs(),"-nobetShots")>=0
                ? Path.Combine(Application.persistentDataPath,"DevCapture") : Application.persistentDataPath,
            "night-shift-save.json");
        public static bool TryLoad(out GameCheckpoint checkpoint,Func<GameCheckpoint,bool> validate=null){
            foreach(var path in new[]{FilePath,FilePath+".bak"}){
                try{if(!File.Exists(path))continue;
                    var saved=JsonUtility.FromJson<GameCheckpoint>(File.ReadAllText(path));
                    if(saved==null || saved.version!=1 || saved.heroes==null || saved.completed==null)continue;
                    if(validate!=null && !validate(saved))continue;
                    checkpoint=saved;return true;
                }catch(Exception error){Debug.LogWarning("[Night Shift] Could not read checkpoint: "+error.Message);}
            }
            checkpoint=null;return false;
        }
        public static bool Save(GameCheckpoint checkpoint){
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string temp=FilePath+".tmp";
                File.WriteAllText(temp,JsonUtility.ToJson(checkpoint,true));
                if(File.Exists(FilePath))File.Replace(temp,FilePath,FilePath+".bak");
                else File.Move(temp,FilePath);
                return true;
            }catch(Exception error){Debug.LogError("[Night Shift] Could not save checkpoint: "+error.Message);return false;}
        }
    }
}
