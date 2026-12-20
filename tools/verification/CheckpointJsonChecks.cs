using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Nobet.Core.Content;
using Nobet.Core.Dispatching;
using Nobet.Core.Stats;
class CheckpointJsonChecks
{
    public static int Main(string[] args){
        var json=new JavaScriptSerializer();var directory=Path.Combine(args[0],"Assets/Nobet/Resources/Content");
        var campaign=json.Deserialize<CampaignDef>(File.ReadAllText(Path.Combine(directory,"campaign.json")));
        var roster=json.Deserialize<HeroRosterDef>(File.ReadAllText(Path.Combine(directory,"heroes.json")));
        int checkpoints=0;
        for(int seed=0;seed<100;seed++){
            var game=DispatchGame.FromContent(campaign,roster,new SystemRandomSource(seed));game.Start();int guard=0;
            while(game.Phase!=GamePhase.CampaignEnd && guard++<50){
                if(game.Phase==GamePhase.Planning){
                    if(game.NoOneAvailable){if(game.CanRecallResting)game.RecallResting();else{game.Forfeit();continue;}}
                    foreach(var hero in game.Heroes.Where(h=>h.IsAvailable).OrderByDescending(h=>StatBlock.All.Sum(s=>Math.Min(h.EffectiveStats[s],game.CurrentMission.Requirements[s]))).Take(game.CurrentMission.Slots).ToList())game.ToggleHero(hero);
                    game.Dispatch();
                }else if(game.Phase==GamePhase.Disruption){
                    var previews=game.PreviewDisruption();game.ResolveDisruption(seed%previews.Count);
                }else if(game.Phase==GamePhase.RewindOffer)game.AcceptFailure();
                else if(game.Phase==GamePhase.Debrief){
                    foreach(var hero in game.Heroes)while(hero.UnspentPoints>0){var stat=StatBlock.All.OrderBy(s=>hero.BaseStats[s]).First();if(!game.SpendPoint(hero,stat))break;}
                    var before=game.CaptureCheckpoint();var serialized=json.Serialize(before);
                    var roundtrip=json.Deserialize<GameCheckpoint>(serialized);
                    var restored=DispatchGame.FromContent(campaign,roster,new SystemRandomSource(seed+checkpoints));restored.RestoreCheckpoint(roundtrip);
                    var after=restored.CaptureCheckpoint();
                    if(json.Serialize(before)!=json.Serialize(after))throw new Exception("Checkpoint round trip changed progress at seed "+seed);
                    game=restored;checkpoints++;
                }else throw new Exception("Unexpected phase");
            }
            if(game.Completed.Count!=5 || game.Phase!=GamePhase.CampaignEnd)throw new Exception("Resume blocked campaign.");
        }
        Console.WriteLine(checkpoints+" JSON checkpoints restored exactly across 100 complete campaigns.");return 0;
    }
}
