using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre
    {
        void SetTrialArmies(){
            input=JsonConvert.DeserializeObject<BattleInputSnapshot>(Resources.Load<TextAsset>("AmbushTrial").text);
            input.RulesVersion=rules.Version;
        }
        void StartWoodlandTrial(){
            briefPanel.SetActive(false);hud.SetActive(true);started=true;slice=0;speed=4;
            BuildIntelPanel((RectTransform)hud.transform,true);intelPanel.gameObject.SetActive(false);
            Advance();
        }
        IEnumerator PlayHeroTrial(){
            StartWoodlandTrial();Maneuver();
            var rider=bands["H6"].Squad;
            while(!sim.Complete && (!rider.Concealed || rider.Moving || sim.LocalReadyAt(rider.Side)>sim.Tick+1))yield return null;
            if(sim.Complete)yield break;
            speed=1;TogglePause();
            var panel=Panel("林口战机",canvas,34,225,450,198,C("25332d"));
            panel.GetComponent<Image>().raycastTarget=true;
            Label(panel,"韩昭 · 林口伏击",20,12,408,48,30,C("ecd29a"),true);
            Label(panel,"魏弓侧翼暴露。伏骑已就位。",20,70,408,46,22,C("f2e6cc"));
            Button(panel,"单骑突阵",20,130,226,49,()=>{
                Maneuver();panel.gameObject.SetActive(false);
                if(paused)TogglePause();
            },true);
        }
        IEnumerator CaptureAmbushFilm(){
            yield return new WaitForSecondsRealtime(.35f);
            var events=EventSystem.current;
            smokeMouse=events.gameObject.AddComponent<TheatreSmokeMouse>();
            events.GetComponent<StandaloneInputModule>().inputOverride=smokeMouse;
            yield return PlayHeroTrial();
            yield return new WaitForEndOfFrame();
            Check(paused && bands["H6"].Squad.Concealed,"waiting in cover for player order");
            Press(canvas,"单骑突阵");
            speed=16;
            while(finished==null)yield return null;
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
            int frames=0,heroFrames=0;
            while(replaying && frames<400){
                yield return new WaitForEndOfFrame();
                if(!replaying)break;
                if(heroStage!=null){
                    if(heroFrames==0)Debug.Log($"HERO_REPLAY_START frame={frames}");
                    heroFrames++;
                }
                var frame=CaptureFieldFrame();
                File.WriteAllBytes(Path.Combine(folder,$"{frames:D3}.png"),frame.EncodeToPNG());Destroy(frame);
                frames++;
            }
            var samples=new float[chargeScore.samples];
            chargeScore.GetData(samples,0);
            using(var stream=new BinaryWriter(File.Create(Path.Combine(captureDir,"charge.pcm"))))
                foreach(float sample in samples)stream.Write((short)(32767*sample));
            Check(!replaying && heroFrames>=165,"complete charge sequence in replay");
            Check(JsonConvert.SerializeObject(sim.Report())==outcome,"ambush replay preserves ledger");
            Debug.Log($"AMBUSH_FILM_COMPLETE frames={frames} heroFrames={heroFrames} fps=30");Application.Quit(0);
        }
    }
}
