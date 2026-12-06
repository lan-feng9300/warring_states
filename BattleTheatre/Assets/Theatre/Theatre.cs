using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using CommandType = WarringStates.BattleCore.CommandType;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using WarringStates.BattleCore;
using WarringStates.BattleCore.FieldBattle;

namespace Hexi
{
    public sealed partial class Theatre : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install(){
            SceneManager.sceneLoaded-=Boot;
            SceneManager.sceneLoaded+=Boot;
        }
        static void Boot(Scene scene,LoadSceneMode mode){
            if(scene.name=="Field" && FindFirstObjectByType<Theatre>()==null)new GameObject("河西列阵").AddComponent<Theatre>();
        }
        readonly Dictionary<string,WarBand> bands=new Dictionary<string,WarBand>();
        readonly Dictionary<string,int> strength=new Dictionary<string,int>();
        readonly List<(string message,Vector2 position,float until)> damage=new List<(string,Vector2,float)>();
        FieldBattleSimulation sim; BattleInputSnapshot input;JObject data;Camera eye;Volley volley;FieldRules rules;
        Font font,serif;Sprite pixel;bool started,paused,closeView,scouted=true;float slice=1,visualTime,focusUntil,shake,speed=1;
        Vector2 focusPoint;string caption="",captureDir;bool shotBrief,shotFight,shotHighlight;
        public static Vector2 GroundOffset(float forward,float side)=>new Vector2(.85f*forward+.17f*side,.7071f*(.97f*side-.20f*forward));
        public static Vector2 FieldPoint(float lateral,float depth)=>GroundOffset(depth-32,lateral-12);

        void Start(){
            Application.runInBackground=true;Application.targetFrameRate=60;UnityEngine.Random.InitState(391);
            eye=new GameObject("斜投影战场相机").AddComponent<Camera>();eye.orthographic=true;eye.transform.position=new Vector3(0,1,-30);
            eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=Cutout.Ink("b6b7a8");
            font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Heiti SC","Microsoft YaHei","Arial"},24);
            serif=Font.CreateDynamicFontFromOSFont(new[]{"Songti SC","STSong","PingFang SC","Arial"},36);
            pixel=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),new Vector2(.5f,.5f),Texture2D.whiteTexture.width);
            var args=Environment.GetCommandLineArgs();int idx=Array.IndexOf(args,"--theatre-capture");if(idx>=0 && idx+1<args.Length){captureDir=args[idx+1];Directory.CreateDirectory(captureDir);}
            data=JObject.Parse(Resources.Load<TextAsset>("Hexi").text);
            rules=JsonConvert.DeserializeObject<FieldRules>(Resources.Load<TextAsset>("balance_battle_v01").text);
            rules.Units[(int)UnitType.Archer].Range=(decimal)data["ArcherRange"];
            input=new BattleInputSnapshot{BattleId="河西秋原",RulesVersion=rules.Version,Seed=(uint)data["Seed"],
                Player=Army(true),Enemy=Army(false),Woodland=data["Woodland"].ToObject<CoverPatch[]>()};
            sim=new FieldBattleSimulation(rules,input);new AutumnPlain().Build(transform,input.Woodland);volley=new Volley(transform);
            var blur=Cutout.Haze();var mist=new Material(Shader.Find("Sprites/Default"));mist.mainTexture=blur.texture;
            var sprites=new Dictionary<(UnitType,bool),Sprite[]>();var flags=new[]{Cutout.Flag(false),Cutout.Flag(true)};
            foreach(var s in sim.Squads){bool red=s.Side==BattleSide.Enemy;var key=(s.Unit,red);
                if(!sprites.TryGetValue(key,out var p)){p=Enumerable.Range(0,3).Select(i=>Cutout.Soldier(s.Unit,red,i)).ToArray();sprites[key]=p;}
                bands[s.Id]=new WarBand(s,transform,p,flags[red?1:0],blur,pixel,mist);strength[s.Id]=s.Soldiers;
            }
            CreateUI();Brief();FrameCamera(0);if(captureDir!=null)StartCoroutine(CaptureRun());
        }
        ArmyInput Army(bool han){
            var rows=(JArray)data[han?"Han":"Wei"];var prefix=han?"H":"W";
            return new ArmyInput{CommanderId=han?"韩昭":"魏将",Stance=han?Stance.Steady:Stance.Assault,
                Controller=han?(AiTemplate?)null:AiTemplate.CentralBreakthrough,
                Squads=rows.Select((r,i)=>new SquadFixture{Id=prefix+i,Unit=(UnitType)Enum.Parse(typeof(UnitType),(string)r[0]),
                    Column=(int)r[1],Row=(int)r[2],Soldiers=(int)r[3],Morale=78,Energy=90,Training=75,Formation=85,
                    Role=prefix+i==(string)data["HiddenId"]?SquadRole.Reserve:SquadRole.Frontline}).ToArray()};
        }
        void Begin(){started=true;slice=0;briefPanel.SetActive(false);hud.SetActive(true);Advance();UpdateHud();}
        BattleCommand pending;
        bool sentToWood;
        void Maneuver(){
            if (sim.Complete || pending!=null) return;
            var rider=sim.Squads.First(s=>s.Side==BattleSide.Player && s.Unit==UnitType.Cavalry);
            var target=sim.Squads.Where(s=>s.Side==BattleSide.Enemy && s.Active && !s.Concealed)
                .OrderByDescending(s=>s.Unit==UnitType.Archer).ThenBy(s=>Math.Abs(s.X-rider.X)+Math.Abs(s.Y-rider.Y)).FirstOrDefault();
            if(sentToWood && target==null)return;
            pending=new BattleCommand{Id="player/"+(sim.Tick+1),Tick=sim.Tick+1,Side=BattleSide.Player,SquadId=rider.Id,
                Type=sentToWood?CommandType.Charge:CommandType.EnterWoodland,TargetSquadId=sentToWood?target.Id:null};
            lastEvent.text=sentToWood?"已传令：伏骑出击":"已传令：骑兵入林";
        }
        void Advance(){
            if(sim.Complete)return;
            var result=sim.Advance(pending==null?Array.Empty<BattleCommand>():new[]{pending});
            if(pending!=null){
                var feedback=result.Events.FirstOrDefault(e=>e.ContributingCommandIds.Contains(pending.Id));
                if(feedback!=null && feedback.Type=="Accepted")sentToWood=!sentToWood;
                else if(feedback!=null)lastEvent.text=feedback.Reason;
                pending=null;
            }
            foreach(var b in bands.Values){b.From=b.Position;b.Destination=FieldPoint((float)b.Squad.X,(float)b.Squad.Y);}
            // Keep opposing rank footprints separated at contact in the presentation layer.
            for(int pass=0;pass<5;pass++)foreach(var left in bands.Values.Where(b=>b.Squad.Active && b.Squad.Side==BattleSide.Player))
            foreach(var right in bands.Values.Where(b=>b.Squad.Active && b.Squad.Side==BattleSide.Enemy)){
                var d=right.Destination-left.Destination;
                if(Mathf.Abs(d.y)>2.5f || Mathf.Abs(d.x)>left.Footprint+right.Footprint)continue;
                float push=(left.Footprint+right.Footprint-Mathf.Abs(d.x))*.5f*(d.x>=0?1:-1);
                left.Destination-=Vector2.right*push;right.Destination+=Vector2.right*push;
            }
            foreach(var b in bands.Values){
                var s=b.Squad;int lost=strength[s.Id]-s.Soldiers;strength[s.Id]=s.Soldiers;
                if(lost>0){
                    if(lost>=6 && sim.Tick%3==0)damage.Add(("−"+lost,b.Position,visualTime+1));
                    var contact=bands.Values.FirstOrDefault(v=>v.Squad.Active && v.Squad.Side!=s.Side &&
                        Math.Abs(v.Squad.X-s.X)+Math.Abs(v.Squad.Y-s.Y)<=rules.Deployment.MeleeRange);
                    if(contact!=null)volley.Clash((b.Position+contact.Position)*.5f+Vector2.up*.7f);
                }
                if(s.Unit!=UnitType.Archer || !s.Active || s.Concealed || s.TargetId==null || !bands.TryGetValue(s.TargetId,out var f) || f.Squad.Concealed)continue;
                decimal reach=Math.Abs(s.X-f.Squad.X)+Math.Abs(s.Y-f.Squad.Y);
                bool highlight=result.Events.Any(e=>e.Type=="Archer"&&e.SourceSquadId==s.Id);
                if(reach>rules.Deployment.MeleeRange && reach<=rules.Units[(int)s.Unit].Range && (highlight || sim.Tick%3==1))
                    volley.Fire(b.Position,f.Destination,highlight);
            }
            foreach(var e in result.Events){
                if(e.SourceSquadId==null || !bands.TryGetValue(e.SourceSquadId,out var b))continue;
                string title=e.Type switch{"Archer"=>"万箭齐发","Spear"=>"拒马反击","Cavalry"=>"侧后破阵","Shield"=>"重步压阵",_=>null};
                if(e.Type=="ChargeBlocked"||e.Type=="Spear")b.Brace();if(title==null)continue;
                caption=title;focusPoint=b.Position;if(e.TargetSquadId!=null && bands.TryGetValue(e.TargetSquadId,out var f))focusPoint=f.Position+Vector2.up*.8f;
                focusUntil=visualTime+1.15f;shake=.11f;lastEvent.text=$"第 {sim.Tick} 秒   {(b.Squad.Side==BattleSide.Player?"韩军":"魏军")} · {title}";
            }
            if(sim.Complete){var r=sim.Report();lastEvent.text=r.Reason+"   ·   "+(r.Outcome==BattleOutcome.Draw?"平局":r.Outcome==BattleOutcome.PlayerVictory?"韩军胜":"魏军胜");}
        }
        void Update(){
            if(sim==null)return;
            if(Input.GetKeyDown(KeyCode.Space)){if(!started)Begin();else TogglePause();}
            if(Input.GetKeyDown(KeyCode.Z))closeView=!closeView;
            float dt=paused?0:Mathf.Min(Time.unscaledDeltaTime,.1f)*speed;
            if(started){visualTime+=dt;slice+=dt;while(slice>=1){slice-=1;Advance();}}
            foreach(var b in bands.Values)b.Animate(sim.Complete?1:slice,dt,visualTime,started&&!sim.Complete);
            volley.Animate(dt);FrameCamera(dt);UpdateHud();
        }
        void FrameCamera(float dt){
            float size=Mathf.Max(15.2f,28.3f/eye.aspect)*(closeView?.76f:1);
            if(!started)size*=1.03f;
            eye.orthographicSize=size;
            float x=!started?4f:0;var pos=new Vector3(x,2,-30);
            if(shake>0){pos+=(Vector3)UnityEngine.Random.insideUnitCircle*shake;shake=Mathf.Max(0,shake-dt*.4f);}
            eye.transform.position=pos;
        }
        void TogglePause(){paused=!paused;foreach(var b in bands.Values)b.PauseDust(paused);}
        IEnumerator CaptureRun(){
            yield return new WaitForSecondsRealtime(.8f);yield return Capture("01-敌情简报");shotBrief=true;Begin();
            while(!sim.Complete && !(shotFight&&shotHighlight)){
                yield return null;bool horseDust=bands.Values.Any(b=>b.Squad.Side==BattleSide.Enemy&&b.Squad.Unit==UnitType.Cavalry&&visualTime-b.LastDust<.35f);
                if(!shotFight && volley.Airborne>=42 && horseDust && focusUntil<=visualTime){yield return Capture("02-盾墙箭雨与骑阵");shotFight=true;}
                if(!shotHighlight && volley.Airborne>=20 && focusUntil-visualTime>.3f){yield return Capture("03-高光");shotHighlight=true;}
            }
            Debug.Log($"THEATRE_CAPTURE brief={shotBrief} battlefield={shotFight} highlight={shotHighlight} tick={sim.Tick}");
            Application.Quit(shotFight&&shotHighlight?0:2);
        }
        IEnumerator Capture(string name){yield return new WaitForEndOfFrame();var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(captureDir,name+".png"),tex.EncodeToPNG());Destroy(tex);Debug.Log($"Captured {name} tick={sim.Tick} arrows={volley.Airborne}");}
    }
}
