using System;
using System.Collections;
using System.IO;
using System.Linq;
using Nobet.Core.Dispatching;
using UnityEngine;

namespace Nobet.UnityAdapter
{
    /// <summary>
    /// Development helper, inactive unless the player is started with "-nobetShots &lt;folder&gt;".
    /// It plays one whole shift automatically (simple team choice), saves screenshots of every
    /// screen type and quits. Used to check the UI from the command line without clicking by hand.
    /// </summary>
    public sealed class DevCapture : MonoBehaviour
    {
        private string folder;
        private int shot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-nobetShots");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("DevCapture");
            go.AddComponent<DevCapture>().folder = args[i + 1];
            DontDestroyOnLoad(go);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSeconds(1f);
            yield return Shot("intro");

            var controller = FindAnyObjectByType<DispatchController>();
            var game = controller != null ? controller.Game : null;
            if (game == null) { Application.Quit(); yield break; }

            game.Start();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("m1_planning");

            int guard = 0;
            while (game.Phase != GamePhase.CampaignEnd && guard++ < 20)
            {
                if (game.Phase == GamePhase.Planning)
                {
                    // Show one hero's detail popover on the first mission.
                    if (game.MissionNumber == 1)
                    {
                        controller.SelectHero(game.Heroes[0]);
                        yield return new WaitForSeconds(0.3f);
                        yield return Shot("m1_hero_detail");
                        controller.SelectHero(game.Heroes[2]); // same as clicking the 3rd tab
                        yield return new WaitForSeconds(0.3f);
                        yield return Shot("m1_hero_tab3");

                        // Preview the other two cards of the first hero (dev capture only), then restore.
                        var first = game.Heroes[0];
                        for (int s = 0; s < Core.Heroes.Hero.SuperStreak; s++) first.RecordMissionOutcome(true);
                        controller.SelectHero(first);
                        yield return new WaitForSeconds(0.3f);
                        yield return Shot("m1_card_super");
                        first.SetCondition(new Core.Heroes.InjuredCondition(2));
                        controller.SelectHero(null);
                        yield return new WaitForSeconds(0.3f);
                        yield return Shot("m1_card_injured");
                        first.RecordMissionOutcome(false);
                        first.SetCondition(Core.Heroes.AvailableCondition.Instance);
                        controller.SelectHero(null);
                    }

                    if (game.NoOneAvailable)
                    {
                        yield return Shot($"m{game.MissionNumber}_no_one_available");
                        if (game.CanRecallResting) game.RecallResting();
                        else if (game.CanForfeit) { game.Forfeit(); continue; }
                    }

                    // Simple pick: strongest available heroes for this mission's requirements.
                    var req = game.CurrentMission.Requirements;
                    var picks = game.Heroes.Where(h => h.IsAvailable)
                        .OrderByDescending(h => Core.Stats.StatBlock.All.Sum(s => Math.Min(h.EffectiveStats[s], req[s])))
                        .Take(game.CurrentMission.Slots).ToList();
                    foreach (var h in picks) game.ToggleHero(h);
                    yield return new WaitForSeconds(0.3f);
                    yield return Shot($"m{game.MissionNumber}_team");

                    controller.DispatchWithTravel();
                    yield return new WaitForSeconds(1.0f);
                    if (game.MissionNumber == 1) yield return Shot("m1_travel");
                    yield return new WaitForSeconds(1.2f);
                }
                else if (game.Phase == GamePhase.Disruption)
                {
                    yield return Shot($"m{game.MissionNumber}_disruption");
                    var best = game.PreviewDisruption().Select((p, i) => (p, i)).OrderByDescending(x => x.p.Chance).First().i;
                    game.ResolveDisruption(best);
                    yield return new WaitForSeconds(0.3f);
                }
                else if (game.Phase == GamePhase.RewindOffer)
                {
                    yield return Shot($"m{game.MissionNumber}_rewind");
                    game.Rewind();
                    yield return new WaitForSeconds(0.3f);
                }
                else if (game.Phase == GamePhase.Debrief)
                {
                    yield return Shot($"m{game.MissionNumber}_debrief");
                    foreach (var h in game.Heroes)
                        while (h.UnspentPoints > 0 && game.SpendPoint(h, Core.Stats.StatBlock.All.OrderBy(s => h.BaseStats[s]).First())) { }
                    game.Continue();
                    yield return new WaitForSeconds(0.4f);
                }
                else
                {
                    yield return null;
                }
            }

            yield return new WaitForSeconds(0.3f);
            yield return Shot("ending");
            Application.Quit();
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{++shot:00}_{name}.png"));
            yield return null;
            yield return null;
        }
    }
}
