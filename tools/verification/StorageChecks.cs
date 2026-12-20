using System;
using System.IO;
using System.Web.Script.Serialization;
using Nobet.Core.Dispatching;
using Nobet.UnityAdapter;
namespace UnityEngine {
    public static class Application { public static string persistentDataPath; }
    public static class Debug { public static void LogWarning(object x){} public static void LogError(object x){} }
    public static class JsonUtility {
        public static T FromJson<T>(string text)=>new JavaScriptSerializer().Deserialize<T>(text);
        public static string ToJson(object value,bool pretty)=>new JavaScriptSerializer().Serialize(value);
    }
}
class StorageChecks {
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    public static int Main(string[] args){
        UnityEngine.Application.persistentDataPath=Path.Combine(args[0],"Logs/IndependentChecks/SaveStoreTest-"+Guid.NewGuid().ToString("N"));
        var first=new GameCheckpoint {nextMission="first",heroes=new HeroProgress[0],completed=new CompletedProgress[0]};
        var second=new GameCheckpoint {nextMission="second",heroes=new HeroProgress[0],completed=new CompletedProgress[0]};
        Check(CheckpointStore.Save(first),"First save");Check(CheckpointStore.Save(second),"Atomic replacement");
        GameCheckpoint result;Check(CheckpointStore.TryLoad(out result)&&result.nextMission=="second","Read latest");
        Check(CheckpointStore.TryLoad(out result,c=>c.nextMission!="second")&&result.nextMission=="first","Semantic validation falls back to backup");
        File.WriteAllText(CheckpointStore.FilePath,"corrupted");
        Check(CheckpointStore.TryLoad(out result)&&result.nextMission=="first","Corrupt primary falls back to backup");
        File.WriteAllText(CheckpointStore.FilePath+".bak","corrupted");
        Check(!CheckpointStore.TryLoad(out result),"Invalid files cannot enable Continue");
        Console.WriteLine("6 save-store checks passed: atomic replace, newest checkpoint, backup recovery and invalid-save rejection. Test files isolated under Logs/IndependentChecks.");return 0;
    }
}
