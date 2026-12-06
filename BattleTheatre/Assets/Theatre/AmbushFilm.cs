using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre
    {
        void SetTrialArmies(){
            input=JsonConvert.DeserializeObject<BattleInputSnapshot>(Resources.Load<TextAsset>("AmbushTrial").text);
            input.RulesVersion=rules.Version;
        }
        IEnumerator CaptureAmbushFilm(){
            yield return new WaitForSecondsRealtime(.35f);
            var events=EventSystem.current;
            smokeMouse=events.gameObject.AddComponent<TheatreSmokeMouse>();
            events.GetComponent<StandaloneInputModule>().inputOverride=smokeMouse;
            briefPanel.SetActive(false);hud.SetActive(true);started=true;slice=0;speed=4;
            BuildIntelPanel((RectTransform)hud.transform,true);intelPanel.gameObject.SetActive(false);
            Advance();yield return new WaitForEndOfFrame();
            Press(hud.transform,"打开军令");yield return new WaitForEndOfFrame();Press(orderPanel,"伏骑入林 / 出击");
            var rider=sim.Squads.Single(s=>s.Id=="H6");
            while(!sim.Complete && sim.Tick<50 && (!rider.Concealed || rider.Moving || sim.LocalReadyAt(rider.Side)>sim.Tick+1))yield return null;
            Check(!sim.Complete && rider.Concealed && !rider.Moving,"cavalry reached woodland and waited");
            Press(hud.transform,"打开军令");yield return new WaitForEndOfFrame();Press(orderPanel,"伏骑入林 / 出击");
            speed=16;
            while(!sim.Complete)yield return null;
            var m=film.FindIndex(v=>v.Title=="侧后破阵" && v.Comment.Contains("冲出林地"));
            if(m<0)Debug.Log("TRIAL_EVENTS "+string.Join(" | ",film.Take(22).Select(v=>$"{v.Tick} {v.Comment}")));
            Check(m>=0 && featured.Contains(m),"recorded an actual woodland flank break");
            Debug.Log($"AMBUSH_LEDGER tick={film[m].Tick} commands={orders.Count} {film[m].Comment}");
            var outcome=JsonConvert.SerializeObject(finished.Report());
            yield return new WaitForEndOfFrame();
            while(clip!=m)Press(resultSheet,"下一条");
            Time.captureFramerate=30;recordFrames=true;
            Press(resultSheet,"查看集锦");Check(replaying,"start real highlight reel");
            var folder=Path.Combine(captureDir,"frames");Directory.CreateDirectory(folder);
            for(int i=0;i<150;i++){
                yield return new WaitForEndOfFrame();
                Check(replaying,"continuous clip frame "+i);
                var frame=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder,$"{i:D3}.png"),frame.EncodeToPNG());Destroy(frame);
            }
            while(replaying)yield return null;
            Check(JsonConvert.SerializeObject(sim.Report())==outcome,"ambush replay preserves ledger");
            Debug.Log("AMBUSH_FILM_COMPLETE frames=150 fps=30");Application.Quit(0);
        }
    }
}
