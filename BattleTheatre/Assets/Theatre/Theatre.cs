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
            if(scene.name!="Field" || FindFirstObjectByType<Theatre>()!=null)return;
            SceneManager.SetActiveScene(scene);new GameObject("河西列阵").AddComponent<Theatre>();
        }
        readonly Dictionary<string,WarBand> bands=new Dictionary<string,WarBand>();
        readonly Dictionary<string,int> strength=new Dictionary<string,int>();
        struct LossNotice {
            public int Tick,Lost;
            public ImpactKind Kind;
            public string Target;
            public Vector2 Position;
            public float Until;
        }
        readonly List<LossNotice> damage=new List<LossNotice>();
        void NotifyLoss(FieldImpact hit,Vector2 position){
            int existing=damage.FindIndex(n=>n.Tick==sim.Tick && n.Kind==hit.Kind && n.Target==hit.Target);
            if(existing>=0){var n=damage[existing];n.Lost+=hit.Lost;damage[existing]=n;return;}
            damage.Add(new LossNotice{Tick=sim.Tick,Lost=hit.Lost,Kind=hit.Kind,Target=hit.Target,Position=position,Until=visualTime+1});
        }
        FieldCasualties fallen;
        readonly List<(FieldImpact hit,float due)> impacts=new List<(FieldImpact,float)>();
        FieldBattleSimulation sim; BattleInputSnapshot input;JObject data;Camera eye;Volley volley;FieldRules rules;
        Font font,serif;Sprite pixel;bool started,paused,closeView,scouted=true;float slice=1,visualTime,focusUntil,shake,speed=1;
        Vector2 focusPoint;string caption="",captureDir;bool shotBrief,shotFight,shotHighlight;
        public static Vector2 GroundOffset(float forward,float side)=>new Vector2(.85f*forward+.17f*side,.7071f*(.97f*side-.20f*forward));
        public static Vector2 FieldPoint(float lateral,float depth)=>GroundOffset(depth-32,lateral-12);

        bool ambushTrial,recordFrames,warming;
        float FrameSeconds=>recordFrames?1f/30:Time.unscaledDeltaTime;
        float breakTime=-100;
        Vector2 breakPoint;
        UnityEngine.UI.Text breakBanner;
        AudioSource whinny;
        void Start(){
            Application.runInBackground=true;Application.targetFrameRate=60;UnityEngine.Random.InitState(391);
            eye=new GameObject("斜投影战场相机").AddComponent<Camera>();eye.orthographic=true;eye.transform.position=new Vector3(0,1,-30);
            eye.gameObject.AddComponent<AudioListener>();whinny=gameObject.AddComponent<AudioSource>();
            whinny.playOnAwake=false;whinny.clip=Resources.Load<AudioClip>("CavalryWhinny");
            eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=Cutout.Ink("b6b7a8");
            font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Heiti SC","Microsoft YaHei","Arial"},24);
            serif=Font.CreateDynamicFontFromOSFont(new[]{"Songti SC","STSong","PingFang SC","Arial"},36);
            pixel=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height),new Vector2(.5f,.5f),Texture2D.whiteTexture.width);
            var args=Environment.GetCommandLineArgs();int idx=Array.IndexOf(args,"--theatre-capture");if(idx>=0 && idx+1<args.Length){captureDir=args[idx+1];Directory.CreateDirectory(captureDir);}
            data=JObject.Parse(Resources.Load<TextAsset>("Hexi").text);
            rules=JsonConvert.DeserializeObject<FieldRules>(Resources.Load<TextAsset>("balance_battle_v01").text);
            rules.Units[(int)UnitType.Archer].Range=(decimal)data["ArcherRange"];
            input=new BattleInputSnapshot{BattleId="河西秋原",RulesVersion=rules.Version,Seed=(uint)data["Seed"],
                Player=CampaignMatch.Army(data,true),Enemy=CampaignMatch.Army(data,false),Woodland=data["Woodland"].ToObject<CoverPatch[]>()};
            if(CampaignMatch.Current!=null){
                var match=CampaignMatch.Current;
                match.Player.Muster(input.Player);match.Enemy.Muster(input.Enemy);
                input.BattleId=match.Id;input.Seed=match.Seed;
            }
            bool preview=args.Contains("--hero-preview");
            ambushTrial=preview || (captureDir!=null && args.Contains("--ambush-film"));
            if(ambushTrial)SetTrialArmies();
            NameFormations(input.Player,Friendly);NameFormations(input.Enemy,Hostile);
            sim=new FieldBattleSimulation(rules,input);new AutumnPlain().Build(transform,input.Woodland);volley=new Volley(transform);
            var blur=Cutout.Haze();fallen=new FieldCasualties(transform,blur);var mist=new Material(Shader.Find("Sprites/Default"));mist.mainTexture=blur.texture;
            var sprites=new Dictionary<(UnitType,bool),Sprite[]>();var flags=new[]{Cutout.Flag(false),Cutout.Flag(true)};var engine=Cutout.Catapult();
            foreach(var s in sim.Squads){bool red=s.Side==BattleSide.Enemy;var key=(s.Unit,red);
                if(!sprites.TryGetValue(key,out var p)){p=Enumerable.Range(0,3).Select(i=>Cutout.Soldier(s.Unit,red,i)).ToArray();sprites[key]=p;}
                bands[s.Id]=new WarBand(s,transform,p,flags[red?1:0],blur,pixel,mist);strength[s.Id]=s.Soldiers;
                if(s.Id==input.Player.BatteryCrewId||s.Id==input.Enemy.BatteryCrewId)bands[s.Id].EquipBattery(engine);
            }
            CreateUI();Brief();FrameCamera(0);
            if(CampaignMatch.Current!=null && args.Any(arg=>arg=="--gate4-smoke" || arg=="--gate1-smoke" || arg=="--capture-campaign" || arg=="--capture-construction" || arg=="--capture-minor" || arg=="--capture-realms"))StartCoroutine(CaptureCampaignMatch());
            if(preview && captureDir==null)StartCoroutine(PlayHeroTrial());
            if(captureDir!=null)StartCoroutine(ambushTrial?CaptureAmbushFilm():CaptureRun());
        }
        StreamWriter diagnostic;
        void OnDestroy(){diagnostic?.Dispose();}
        void StartDiagnostics(){
            var dir=Environment.GetEnvironmentVariable("FIELD_TRACE_DIR");
            if(string.IsNullOrWhiteSpace(dir))return;
            Directory.CreateDirectory(dir);
            diagnostic=new StreamWriter(Path.Combine(dir,"battle-"+Guid.NewGuid().ToString("N")+".jsonl"));
            diagnostic.WriteLine(JsonConvert.SerializeObject(new {input,rules}));
            sim.Trace=entry=>diagnostic.WriteLine(JsonConvert.SerializeObject(entry));
        }
        void Begin(){
            if(started||!LockDeployment())return;
            StartDiagnostics();
            started=true;slice=0;briefPanel.SetActive(false);hud.SetActive(true);Advance();UpdateHud();
        }
        BattleCommand pending;
        bool sentToWood;
        void Maneuver(){
            if(sim.Complete||pending!=null)return;
            var rider=sim.Squads.FirstOrDefault(s=>s.Side==BattleSide.Player&&s.Unit==UnitType.Cavalry&&s.Active);
            if(rider==null){lastEvent.text="无在场骑队，可先投入骑兵预备队。";return;}
            var target=sim.Squads.Where(s=>s.Side==BattleSide.Enemy && s.Active && !s.Concealed)
                .OrderByDescending(s=>s.Unit==UnitType.Archer).ThenBy(s=>Math.Abs(s.X-rider.X)+Math.Abs(s.Y-rider.Y)).FirstOrDefault();
            if(sentToWood && target==null)return;
            pending=new BattleCommand{Id="player/"+(sim.Tick+1),Tick=sim.Tick+1,Side=BattleSide.Player,SquadId=rider.Id,
                Type=sentToWood?CommandType.Charge:CommandType.EnterWoodland,TargetSquadId=sentToWood?target.Id:null};
            lastEvent.text=sentToWood?"已传令：伏骑出击":"已传令：骑兵入林";
            receipt.text=lastEvent.text+(paused?"　·　点继续执行":"");
        }
        string firstSpecialtyMoment;
        void Advance(){
            if(sim.Complete)return;
            if(!replaying && pending!=null){
                orders.Add(pending);
                if(pending.Type==CommandType.Charge && pending.SquadId!=null)
                    previousAim[pending.Id]=bands[pending.SquadId].Squad.TargetId;
            }
            var result=sim.Advance(replaying?OrdersAt(sim.Tick+1):pending==null?Array.Empty<BattleCommand>():new[]{pending});
            if(diagnostic!=null && !replaying){
                diagnostic.WriteLine(JsonConvert.SerializeObject(result));
                if(sim.Complete){
                    var report=sim.Report();
                    diagnostic.WriteLine(JsonConvert.SerializeObject(new {report,orders}));
                    var path=((FileStream)diagnostic.BaseStream).Name;
                    File.WriteAllLines(Path.ChangeExtension(path,"txt"),new[]{
                        PlaceName+"　"+report.Outcome+"　"+report.Reason,
                        $"判定 {report.DecisionTick} 秒　结束 {report.ElapsedTicks} 秒　种子 {report.Seed}"
                    }.Concat(sim.Squads.Select(s=>
                        $"{s.Id}　最后造成减员　{(s.LastEffectiveAttack == 0 ? "全场无有效减员" : s.LastEffectiveAttack + " 秒")}"))
                    .Concat(orders.Select(c=>$"第 {c.Tick} 秒下令　{c.Type}　{c.Stance}　{c.SquadId}　{c.TargetSquadId}"))
                    .Concat(report.Armies.SelectMany(a=>a.Squads.Select(s=>
                        $"{a.CommanderId} / {s.Id}　初始 {s.Initial}　归队 {s.Returned}　阵亡 {s.Dead}　轻/重伤 {s.LightWounded}/{s.HeavyWounded}　被俘 {s.Captured}　逃散 {s.Escaped}"))));
                    sim.Trace=null;diagnostic.Dispose();diagnostic=null;
                }
            }
            if(!replaying){FollowOrder(result);battleOutcome=result.Outcome;}
            if(pending!=null){
                var feedback=result.Events.FirstOrDefault(e=>e.ContributingCommandIds.Contains(pending.Id));
                if(feedback?.Type=="Accepted"){
                    if(pending.Type==CommandType.EnterWoodland)sentToWood=true;
                    if(pending.Type==CommandType.Charge && bands.TryGetValue(pending.SquadId,out var actor) && actor.Squad.Unit==UnitType.Cavalry)sentToWood=false;
                    lastEvent.text=pending.Type==CommandType.Charge && pending.SquadId!=null
                        ?$"{FormationName(pending.SquadId)} 领命 → {FormationName(pending.TargetSquadId)}":"军令已受理";
                }else if(feedback!=null)lastEvent.text=feedback.Reason;
                pending=null;
            }
            foreach(var b in bands.Values){
                var s=b.Squad;b.From=b.Position;b.Destination=FieldPoint((float)s.X,(float)s.Y);
                int lost=strength[s.Id]-s.Soldiers;strength[s.Id]=s.Soldiers;
                if(lost>=rules.Tactics.HeavyLoss)Record("阵线重创",$"{FormationName(s.Id)}一息折损 {lost} 人。",b.Destination,b.Destination);
                var contact=s.Active?bands.Values.FirstOrDefault(v=>v.Squad.Active && !v.Squad.Concealed && !s.Concealed && v.Squad.Side!=s.Side &&
                    Math.Abs(v.Squad.X-s.X)<=2*rules.Tactics.HalfWidth+.25m && Math.Abs(v.Squad.Y-s.Y)<=2*rules.Tactics.HalfDepth+.25m):null;
                b.SetContact(contact==null?Vector2.zero:FieldPoint((float)contact.Squad.X,(float)contact.Squad.Y)-b.Destination);
            }
            foreach(var hit in sim.LastImpacts){
                float delay=hit.Kind==ImpactKind.Arrow?Volley.ArrowImpactTime:0;
                impacts.Add((hit,visualTime+delay));
            }
            foreach(var e in result.Events){
                if((e.Type=="Enclosed" || e.Type=="Capture") && e.TargetSquadId!=null &&
                    bands.TryGetValue(e.TargetSquadId,out var guard)){
                    var army=guard.Squad.Side==BattleSide.Player?input.Player:input.Enemy;
                    if(army.CommanderGuardId==guard.Squad.Id && guard.Squad.Soldiers>0){
                        Record("帅旗被俘",FormationName(guard.Squad.Id)+"撤离受阻，"+army.CommanderId+"落入敌手。",
                            guard.Destination,guard.Destination,priority:4,subject:army.CommanderId,trackedSquad:guard.Squad.Id);
                    }
                }
                if(e.SourceSquadId==null || !bands.TryGetValue(e.SourceSquadId,out var b))continue;
                if(e.Type=="ForestSortie" && !warming){
                    whinny.pitch=replaying?.9f:1f;whinny.Play();
                    if(recordFrames)Debug.Log($"SORTIE_AUDIO reel={reelTime:F4}");
                }
                if(e.Type=="ArrowVolley" && bands.TryGetValue(e.TargetSquadId,out var arrowTarget)){
                    bool enhanced=result.Events.Any(h=>h.Type=="Archer"&&h.SourceSquadId==b.Squad.Id);
                    volley.Fire(b.Destination,arrowTarget.Destination,enhanced);
                }
                if(e.Type=="StoneLaunch" && bands.TryGetValue(e.TargetSquadId,out var aim)){
                    if(!stoneAim.TryGetValue(b.Squad.Id,out var shots))stoneAim[b.Squad.Id]=shots=new Queue<Vector2>();
                    b.LaunchStone();shots.Enqueue(aim.Destination);
                    volley.Throw(b.Destination+Vector2.up*1.2f,aim.Destination,rules.Tactics.StoneFlight);
                }
                if(e.Type=="StoneImpact" && stoneAim.TryGetValue(b.Squad.Id,out var impacts) && impacts.Count>0){
                    var ground=impacts.Dequeue();
                    shake=Mathf.Max(shake,.57f);volley.Clash(ground);
                    Record("砲石落阵",$"{SideName(b.Squad.Side)}军投石车砲石落地，尘环震开。",b.Destination,ground);
                }
                if(e.Type=="CavalryContact" && bands.TryGetValue(e.TargetSquadId,out var struck)){
                    volley.Clash(struck.Destination);shake=.19f;
                    Record("骑兵冲阵",$"{FormationName(b.Squad.Id)}冲击{FormationName(struck.Squad.Id)}。",b.Destination,struck.Destination);
                    if(b.Squad.Side==BattleSide.Player){caption="骑兵冲阵";focusPoint=struck.Destination;focusUntil=visualTime+.9f;lastEvent.text=$"{FormationName(b.Squad.Id)} 冲入 {FormationName(struck.Squad.Id)} 阵前";}
                }
                if(e.Type=="ChargeBlocked" && bands.TryGetValue(e.TargetSquadId,out var stopped) && stopped.Squad.Side==BattleSide.Player){
                    caption="冲锋受阻";focusPoint=b.Destination;focusUntil=visualTime+1;lastEvent.text=$"{FormationName(stopped.Squad.Id)} 被正面枪阵截住";
                }
                if(e.Type=="ChargeBlocked" && bands.TryGetValue(e.TargetSquadId,out var charging)){
                    string leader=b.Squad.Side==BattleSide.Player?input.Player.CommanderId:input.Enemy.CommanderId;
                    Record("拒马拦截",$"{leader}所部{FormationName(b.Squad.Id)}截住{FormationName(charging.Squad.Id)}，取消了这次正面冲锋的爆发。",
                        b.Destination,charging.Destination,priority:2,subject:leader,trackedSquad:b.Squad.Id);
                    Spotlight(leader+"所部 · 拦下冲锋",b.Destination);
                }
                if((e.Type=="Panic" || e.Type=="ReserveArrival") && bands.TryGetValue(e.TargetSquadId,out var affected)){
                    var name=e.Type=="Panic"?"友军动摇":"预备增援";
                    lastEvent.text=$"{name}　{FormationName(affected.Squad.Id)} 士气 {e.MoraleDelta:+0.#;-0.#;0}";
                    Record(name,lastEvent.text,b.Destination,affected.Destination);
                }
                string title=e.Type switch{"Archer"=>"万箭齐发","Spear"=>"拒马反击","Cavalry"=>"侧后破阵","Shield"=>"重步压阵",_=>null};
                if(e.Type=="ChargeBlocked"||e.Type=="Spear")b.Brace();if(title==null)continue;
                bands.TryGetValue(e.TargetSquadId??"",out var f);
                var point=f!=null?f.Destination:b.Destination;
                if(e.Type=="Cavalry" && f!=null){
                    breakTime=visualTime;breakPoint=f.Destination+Vector2.up*.65f;
                    f.BreakRanks();volley.Scatter(breakPoint);shake=.8f;
                    breakBanner.text=f.Squad.Routed?"侧后破阵！敌阵溃散":"侧后破阵！";
                    if(b.Squad.Side==BattleSide.Enemy && f.Squad.Routed)breakBanner.text="侧后破阵！我阵溃散";
                }
                string command=b.Squad.Side==BattleSide.Player?input.Player.CommanderId:input.Enemy.CommanderId;
                string foe=bands.TryGetValue(e.TargetSquadId??"",out var hit)?FormationName(hit.Squad.Id):"敌阵";
                bool directed=e.ContributingCommandIds.Any(id=>orders.Any(o=>o.Id==id));
                bool hero=e.Type=="Cavalry" && f!=null && b.Squad.Side==BattleSide.Player &&
                    (directed || e.Reason=="林地伏骑侧后突袭" || CampaignMatch.Current?.Player.Specialty==(int)UnitType.Cavalry);
                if(hero && showHighlights && (!paused || replaying) && !warming && heroStage==null && (replaying?
                    sim.Tick==film[clip].Tick && film[clip].TrackedSquad==b.Squad.Id:sim.Tick>=lastHeroTick+12)){
                    if(!replaying)lastHeroTick=sim.Tick;
                    StartHero(b,f,$"{foe}　阵型 {e.FormationDelta:0.#}　士气 {e.MoraleDelta:0.#}"+(f.Squad.Routed?"　·　溃退":""));
                }
                string action=directed?"我方军令参与":"编队执行";
                if(e.Type=="Archer"){
                    var targetOrder=orders.LastOrDefault(o=>o.Type==CommandType.Charge &&
                        o.SquadId==e.SourceSquadId && e.ContributingCommandIds.Contains(o.Id));
                    bool redirected=targetOrder!=null && previousAim[targetOrder.Id]!=targetOrder.TargetSquadId &&
                        e.TargetSquadId==targetOrder.TargetSquadId;
                    directed=redirected || orders.Any(o=>o.Type==CommandType.Breakthrough && e.ContributingCommandIds.Contains(o.Id));
                    action=redirected?"按改令目标齐射":targetOrder!=null && targetOrder.TargetSquadId==e.TargetSquadId?
                        "沿原目标自行齐射":"编队自行齐射";
                }
                if(!replaying && b.Squad.Side==BattleSide.Player && firstSpecialtyMoment==null &&
                    CampaignMatch.Current?.Player.Specialty==(int)b.Squad.Unit)
                    firstSpecialtyMoment=$"第 {sim.Tick} 秒　{FormationName(b.Squad.Id)}对{foe}发动{title}";
                Record(title,$"{action} · {command}所部{FormationName(b.Squad.Id)}{(e.Reason=="林地伏骑侧后突袭"?"冲出林地，":"，")}{title}，直取{foe}，士气 {e.MoraleDelta:0.#}、阵型 {e.FormationDelta:0.#}。",b.Destination,point,
                    -e.MoraleDelta-e.FormationDelta,directed, hero?5:f!=null && f.Squad.Routed?3:e.Type=="Cavalry"?2:0,command,b.Squad.Id);
                if(f!=null && f.Squad.Routed)Spotlight(command+"所部 · "+foe+"溃退",point);
                lastEvent.text=$"第 {sim.Tick} 秒   {(SideName(b.Squad.Side)+"军")} · {title}";
            }
            if(sim.Complete && !replaying && heroStage==null)ShowResult();
        }
        void Spotlight(string title,Vector2 point){
            caption=title;focusPoint=point;focusUntil=visualTime+1.5f;
            shake=Mathf.Max(shake,.11f);
        }
        void StepVisuals(float dt,float progress){
            visualTime+=dt;
            foreach(var band in bands.Values){
                band.Animate(progress,dt,visualTime,started&&!sim.Complete);
                if(band.SparkAtContact(dt,out var spot))volley.Clash(spot);
            }
            fallen.Advance(dt);
            for(int i=0;i<impacts.Count;){
                var next=impacts[i];
                if(next.due>visualTime){i++;continue;}
                var hit=next.hit;var band=bands[hit.Target];
                var origin=FieldPoint((float)hit.OriginX,(float)hit.OriginY);
                band.TakeLoss(hit,origin,fallen);impacts.RemoveAt(i);
                NotifyLoss(hit,band.Position);
            }
            volley.Animate(dt,bands,visualTime);
        }
        void Update(){
            if(sim==null)return;
            if(finished!=null&&!replaying)return;
            if(!replaying && Input.GetKeyDown(KeyCode.Space)){if(!started)Begin();else TogglePause();}
            if(Input.GetKeyDown(KeyCode.Z))closeView=!closeView;
            bool inHero=heroStage!=null;
            if(replaying && !inHero){reelTime+=FrameSeconds;if(reelTime>=ClipSeconds){EndClip();FrameCamera(0);return;}}
            float dt=replaying?.5f*FrameSeconds:paused?0:Mathf.Min(Time.unscaledDeltaTime,.1f)*PlaybackRate;
            if(inHero)dt=(!replaying && paused || heroAge<HeroWindup)?0:.2f*FrameSeconds;
            if(started){
                float remaining=dt;
                while(remaining>0 && !sim.Complete){
                    float part=Mathf.Min(remaining,1-slice);slice+=part;remaining-=part;
                    StepVisuals(part,slice);
                    if(slice>=1){slice=0;Advance();if(!inHero && heroStage!=null)break;}
                }
                if(sim.Complete)StepVisuals(remaining,1);
            }else foreach(var band in bands.Values)band.Animate(1,0,visualTime,false);
            FrameCamera(dt);if(replaying)UpdateReplayCaption();if(preparing)PositionCells();if(!replaying)UpdateHud();
            if(started)UpdateLossNotices();
            if(heroStage!=null)DrawHero(paused && !replaying?0:FrameSeconds);
        }
        void FrameCamera(float dt){
            float size=Mathf.Max(15.2f,28.3f/eye.aspect)*(closeView?.76f:1);
            if(!started)size*=1.03f;
            eye.orthographicSize=size;
            float x=!started?4f:0;var pos=new Vector3(x,2,-30);
            if(preparing){eye.orthographicSize=Mathf.Max(12.8f,20.5f/eye.aspect);pos=new Vector3(-16,2,-30);}
            if(replaying){
                float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(reelTime/1.35f));
                Vector2 center=Vector2.Lerp(film[clip].Source,film[clip].Target,.72f);
                pos=Vector3.Lerp(pos,new Vector3(center.x,center.y+1,-30),blend);
                eye.orthographicSize=Mathf.Lerp(size,size*.57f,blend);
            }
            float age=visualTime-breakTime;
            float punch=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.20f))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((age-.86f)/.64f)));
            if(showHighlights && selectedBand==null && started && (finished==null || replaying) && punch>0){
                pos=Vector3.Lerp(pos,new Vector3(breakPoint.x,breakPoint.y+.75f,-30),punch);
                eye.orthographicSize=Mathf.Lerp(eye.orthographicSize,size*.41f,punch);
            }
            bool banner=showHighlights && selectedBand==null && started && (finished==null || replaying) && age>=.02f && age<1.12f;
            breakBanner.gameObject.SetActive(banner);
            if(banner){
                float opacity=Mathf.Clamp01(age*12)*Mathf.Clamp01((1.12f-age)*5);
                breakBanner.color=new Color(1,.84f,.46f,opacity);
                breakBanner.transform.localScale=Vector3.one*(1+.15f*Mathf.Exp(-age*9));
            }
            if(shake>0 && (!paused || replaying)){
                if(showHighlights && selectedBand==null)pos+=new Vector3(Mathf.Sin(visualTime*79),Mathf.Sin(visualTime*113),0)*shake;
                shake=Mathf.Max(0,shake-dt*1.65f);
            }
            eye.transform.position=pos;
        }
        void TogglePause(){paused=!paused;foreach(var b in bands.Values)b.PauseDust(paused);}
        IEnumerator Capture(string name){yield return new WaitForEndOfFrame();var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(captureDir,name+".png"),tex.EncodeToPNG());Destroy(tex);Debug.Log($"Captured {name} tick={sim.Tick} arrows={volley.Airborne}");}
    }
}
