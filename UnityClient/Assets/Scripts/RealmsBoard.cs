using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WarringStates.CampaignCore;

public sealed partial class CampaignBoard
{
    string conquestCity,conquestSeal;
    IEnumerator FocusConquest(RectTransform layer,Vector2 point,RectTransform stamp,RealmWash wash){
        var anchor=new Vector2(point.x,-point.y);
        var baseline=layer.anchoredPosition;
        for(float t=0;layer && t<2.6f;t+=Time.unscaledDeltaTime){
            float focus=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.55f))*Mathf.Clamp01((2.6f-t)/.6f);
            layer.localScale=Vector3.one*(1+.15f*focus);
            layer.anchoredPosition=baseline+focus*(new Vector2(720,-420)-anchor*1.15f);
            wash.Progress=Mathf.Clamp01(t/1.2f);wash.SetVerticesDirty();
            stamp.gameObject.SetActive(t>.38f);stamp.localScale=Vector3.one*(1+1.6f*Mathf.Clamp01((.65f-t)/.27f));
            yield return null;
        }
        if(layer){layer.localScale=Vector3.one;layer.anchoredPosition=baseline;}
    }
    string StateName(string id)=>names[id]+"国";
    bool panelOpen,cityPreview;
    float newsUntil;
    string news;
    void ShowNews(){
        var toast=Box("天下快讯",210,92,790,42,Red);
        var text=Label("天下快讯  ·  "+news,222,92,768,42,20,cream,true);
        StartCoroutine(HideNews(toast,text,newsUntil-Time.unscaledTime));
    }
    IEnumerator HideNews(RectTransform background,Text line,float delay){
        yield return new WaitForSecondsRealtime(delay);
        if(background)Destroy(background.gameObject);
        if(line)Destroy(line.gameObject);
    }
    Color RealmColor(string owner){
        ColorUtility.TryParseHtmlString("#"+cfg.Nations.First(n=>n.Id==owner).Color,out var c);
        return c;
    }
    void SelectTerritory(string id){
        if(choosingCountry){player=world.Cities[id].Owner;Draw();}
        else Inspect(id);
    }
    void Map(){
        float width=panelOpen?964:1392;
        var origin=new Vector2(24,138);
        Vector2 Project(Vector2 p)=>origin+new Vector2(p.x*width/1392,p.y);
        Paint("terrain",24,138,width,565);
        var water=Rect("海疆",24,138,width,565).gameObject.AddComponent<MapStrokes>();
        water.raycastTarget=false;
        var coast=new List<(Vector2,Vector2)>();
        var shapes=new Dictionary<string,TerritoryShape>();
        var borders=new Dictionary<(Vector2,Vector2),string>();
        var centers=new Dictionary<string,(Vector2 sum,float area)>();
        foreach(var city in world.Cities.Values){
            var points=city.Site.Polygon.Select(v=>new Vector2(v[0],v[1])).ToArray();
            string owner=city.Owner,id=city.Site.Id;
            var shape=Rect(id,24,138,width,565).gameObject.AddComponent<TerritoryShape>();
            shapes.Add(id,shape);
            shape.Triangles=city.Site.Triangles;
            shape.Center=Project(nodes[id])-origin;
            shape.Vertices=points.Select(p=>Project(p)-origin).ToArray();
            Color fill=RealmColor(owner);fill.a=panelOpen && selected==id?.96f:.78f;
            shape.color=fill;
            Control("land"+id,shape,()=>SelectTerritory(id),true);
            float twiceArea=0;var moment=Vector2.zero;
            for(int i=0;i<points.Length;i++){
                var a=points[i];var b=points[(i+1)%points.Length];
                float cross=a.x*b.y-b.x*a.y;
                twiceArea+=cross;moment+=(a+b)*cross;
                var key=a.x<b.x || a.x==b.x && a.y<b.y?(a,b):(b,a);
                if(borders.TryGetValue(key,out var first))borders[key]=first==owner?"":"边界";
                else borders[key]=owner;
            }
            centers.TryGetValue(owner,out var total);
            centers[owner]=(total.sum+moment/3,total.area+twiceArea);
        }
        var strokes=Rect("国界与道路",24,138,width,565).gameObject.AddComponent<MapStrokes>();
        strokes.raycastTarget=false;
        void Stroke(Vector2 a,Vector2 b,float w,Color c)=>strokes.Add(a-origin,b-origin,w,c);
        foreach(var edge in borders){
            bool external=edge.Value!="";
            Stroke(Project(edge.Key.Item1),Project(edge.Key.Item2),external?2.7f:1,external?new Color(.27f,.22f,.15f,.81f):new Color(.3f,.26f,.2f,.28f));
        }
        foreach(var edge in borders.Where(e=>e.Value!="" && e.Value!="边界"))coast.Add(edge.Key);
        for(float y=0;y<565;y+=2){
            float shore=0;
            foreach(var (a,b) in coast){
                if((a.y>y)==(b.y>y))continue;
                shore=Mathf.Max(shore,a.x+(b.x-a.x)*(y-a.y)/(b.y-a.y));
            }
            if(shore<875)continue;
            water.Add(new Vector2(shore*width/1392,y),new Vector2(width,y),2.1f,new Color(.40f,.58f,.59f,.44f));
        }
        var captions=new Dictionary<string,UnityEngine.Rect>();
        foreach(var n in world.ActiveNations){
            var center=centers[n.Id];var at=Project(center.sum/center.area);
            var sz=new Vector2(names[n.Id].Length*30+6,34);
            captions[n.Id]=new UnityEngine.Rect(at-sz/2,sz);
        }
        var taken=captions.Values.ToList();
        var markers=new Dictionary<string,Vector2>();
        foreach(var site in cfg.Cities){
            Vector2 anchor=Project(nodes[site.Id]),best=anchor;float min=float.MaxValue;
            // Keep the inscription at the political centroid and place the city below or beside it.
            for(int dx=-60;dx<=60;dx+=12)for(int dy=-48;dy<=48;dy+=8){
                Vector2 at=anchor+new Vector2(dx,dy);
                if(!shapes[site.Id].Contains(at-origin))continue;
                var r=new UnityEngine.Rect(at.x-24,at.y-12,48,44);
                if(r.xMin<24 || r.xMax>24+width || r.yMin<138 || r.yMax>703)continue;
                float score=dx*dx+dy*dy;
                foreach(var obstacle in taken)if(r.Overlaps(obstacle)){
                    score+=1000+80*(Mathf.Min(r.xMax,obstacle.xMax)-Mathf.Max(r.xMin,obstacle.xMin))*(Mathf.Min(r.yMax,obstacle.yMax)-Mathf.Max(r.yMin,obstacle.yMin));
                }
                if(score<min){min=score;best=at;}
            }
            markers[site.Id]=best;taken.Add(new UnityEngine.Rect(best.x-24,best.y-12,48,44));
        }
        foreach(var road in cfg.Roads){
            var a=markers[road[0]];var b=markers[road[1]];
            bool paved=world.IsImperialRoad(player,road[0],road[1]);
            if(paved)Stroke(a,b,4,Ochre);
            else{
                int count=Math.Max(1,Mathf.RoundToInt(Vector2.Distance(a,b)/18));
                for(int i=0;i<count;i++)Stroke(Vector2.Lerp(a,b,i/(float)count),Vector2.Lerp(a,b,(i+.58f)/count),1.3f,new Color(.28f,.24f,.16f,.65f));
            }
        }
        if(panelOpen && !choosingCountry){
            var unit=world.Armies[army];
            string start=unit.At;
            var path=unit.To!=""?new[]{unit.To}:world.RouteTo(army,selected);
            foreach(string next in path){
                Vector2 a=markers[start],b=markers[next],direction=(b-a).normalized;
                Stroke(a,b,6,cream);Stroke(a,b,3.5f,Red);
                Vector2 tip=Vector2.Lerp(a,b,.65f),wing=Vector2.Perpendicular(direction)*5;
                Stroke(tip-direction*10+wing,tip,3,Red);Stroke(tip-direction*10-wing,tip,3,Red);
                start=next;
            }
        }
        foreach(var city in world.Cities.Values){
            var id=city.Site.Id;var at=markers[id];
            float size=(city.Site.Type=="Capital"?40:31)+6*city.CityLevel;
            var icon=CityPiece(city.Site.Type,at.x-size/2,at.y-size*.31f,size,size*.65f);
            Control(choosingCountry && cfg.Nations.Any(n=>n.Base==id)?"pick"+city.Owner:"node"+id,icon,()=>{if(choosingCountry)SelectTerritory(id);else EnterCity(id);},true);
            bool selectedCity=id==selected && panelOpen;
            var cityLabel=Box("城名",at.x-23,at.y+13,46,18,selectedCity?Red:new Color(.95f,.89f,.73f,.76f));
            if(!choosingCountry)Control("cityLabel"+id,cityLabel.GetComponent<Image>(),()=>EnterCity(id),true);
            Label(id+(city.CityLevel>1?" "+city.CityLevel:""),at.x-24,at.y+11,48,23,15,selectedCity?cream:Ink,true,TextAnchor.MiddleCenter);
            if(city.UpgradeMonthsLeft>0){
                var p=world.Nations[city.Owner].ActiveProjects.First(work=>work.Site==id && !work.Landmark.HasValue);
                Progress(p,at.x-68,at.y+35,136);
            }
        }
        foreach(var entry in captions){
            var r=entry.Value;
            Label(names[entry.Key],r.x-2,r.y-2,r.width+4,r.height+4,29,Ink,true,TextAnchor.MiddleCenter);
        }
        if(!choosingCountry && world.Armies[army].To!=""){
            var unit=world.Armies[army];var t=1-unit.Remaining/(float)unit.JourneyTurns;
            ArmyFlag(Vector2.Lerp(markers[unit.At],markers[unit.To],t));
        }
        if(FlagSite!=null)PlayerFlag(markers[FlagSite]+new Vector2(21,-6));
        Box("图签",32,144,199,38,Paper);
        Label("战国群雄裂变舆图",38,145,188,35,22,Ink,true,TextAnchor.MiddleCenter);
        if(choosingCountry)return;
        if(panelOpen)RealmPanel();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        string target=selected;
        if(panelOpen && world.Cities[target].Owner!=player)Btn("annex","模拟吞并选中敌城",694,89,244,38,()=>Act(w=>w.SimulateAnnexation(player,target),"已接管"+target,"吞并失败"),false,panelOpen && world.Cities[target].Owner!=player && !world.Nations[player].IsEliminated);
#endif
    }
    void RealmPanel(){
        var c=world.Cities[selected];string id=selected,owner=c.Owner;bool own=owner==player;
        var n=world.Nations[owner];var start=cfg.Nations.First(v=>v.Id==owner);
        var stationed=world.Armies.Values.Where(a=>a.Nation==owner && a.At==id && a.To=="").Sum(a=>a.Soldiers);
        var forces=world.Armies.Values.Where(a=>a.Nation==owner && a.Soldiers>0).ToArray();
        var holdings=world.Cities.Values.Where(h=>h.Owner==owner).ToArray();
        Paint("scroll",993,138,423,565);
        Box("旗",1021,169,49,53,RealmColor(owner));Label(names[owner],1021,169,49,53,19,White,true,TextAnchor.MiddleCenter);
        Label(id+" · "+CityKind(c),1082,163,232,61,28,Ink,true);
        Btn("closeMap","×",1330,170,54,43,()=>{panelOpen=false;Draw();});
        if(!own){
            Btn("country","国家详情",1023,232,163,42,()=>{cityPreview=false;Draw();},!cityPreview);
            Btn("preview","城池预览",1198,232,172,42,()=>{cityPreview=true;Draw();},cityPreview);
        }
        var aId=army;var force=world.Armies[aId];var route=world.RouteTo(aId,id);
        int turns=0;string prev=force.At;
        foreach(string next in route){turns+=world.TravelTurns(player,prev,next);prev=next;}
        if(own || cityPreview){
            CityPiece(c.Site.Type,1023,own?243:282,105+8*c.CityLevel,78+5*c.CityLevel);
            Label($"{Tier(c)}\n居民 {c.People:N0} · 安抚 {c.PacifyLeft} 月",1154,own?244:283,223,85,17,Ink,true);
            var income=world.CityIncome(c);
            string defense=stationed==0?"空城":$"{stationed/100*100}～{stationed/100*100+99}";
            var occupation=world.OccupationIncome(c,player);
            string value=own?CityBenefit(c):$"夺城首月预计  税 {occupation.tax:0} · 粮 {occupation.grain:0}";
            Label($"驻守 {defense} 人　月税 {income.tax:0} · 月粮 {income.grain:0}\n"+value,1023,own?333:379,352,94,18,Ink);
            if(own)BuildButton(id,null,1023,433,353);
            Btn("enterCity",own && id==Seat?"进入王都全景":"查看城池全景",1023,483,353,41,()=>EnterCity(id));
        }else{
            var status=world.Allied(player,owner)?"同盟":world.AtPeace(player,owner)?"停战":"交战";
            int people=holdings.Sum(h=>h.People)+forces.Sum(a=>a.Soldiers)+n.Prisoners+n.Dispersed+world.Injuries.Where(i=>world.Armies[i.Army].Nation==owner).Sum(i=>i.Count);
            Label($"{StateName(owner)} · {(n.Tier==NationTier.Major?"大国":"小国")} · {status} /   {holdings.Length} 城\n本城守军 {stationed:N0} · 人口 {people:N0}\n估计兵力 {forces.Sum(a=>a.Soldiers):N0} · {forces.Length} 军",1023,284,355,99,21,Ink,true);
            Label((n.Grain>=cfg.Rules.GrainReserve?"粮储充盈":"粮草紧张")+"   ·   "+(n.Silver>=cfg.Rules.SilverReserve?"库银充足":"军费吃紧"),1023,386,355,41,20,Teal,true);
            var lead=world.GeneralFor(world.Armies[owner+"1"]);
            var premier=start.Roster.FirstOrDefault(p=>p.Id=="Premier");
            string staffNote=premier==null?"":premier.Name+" · 治政\n";
            Label(staffNote+(lead==null?"代理主将":lead.Name+" · "+Campaign.Doctrine(lead.Specialty)),1023,432,355,90,19,Ink);
        }
        bool marching=force.To!="";
        string unitName=aId==player+"1"?"一军":"二军";
        string blocked=world.Month>=18?"本局已结束":force.Soldiers<=0?"军团无兵":force.At==id?"已驻本城":
            world.AtPeace(player,owner)?"当前停战":route.Length==0?"无通行路线":
            world.Nations[player].Grain<force.Soldiers*cfg.Rules.MarchGrain?"粮草不足":"";
        string move=marching?(force.Remaining>0?$"{unitName}正前往{force.To}，本段余 {force.Remaining} 旬":$"{unitName}正在{force.To}城下"):
            blocked!=""?unitName+" · "+blocked:$"{turns} 旬  ·  {force.At} → "+string.Join(" → ",route);
        var leader=world.GeneralFor(force);
        Label((leader==null?"代理主将":leader.Name+" · "+Campaign.Doctrine(leader.Specialty))+"\n"+move,1023,522,358,51,18,Ink,true);
        Btn("switchArmy",unitName+" ⇄",1023,575,103,44,()=>{army=aId==player+"1"?player+"2":player+"1";Draw();},false,world.Armies.ContainsKey(player+"2"));
        if(marching){
            string next=force.To;
            Btn("marchTurn","向"+next+" · 进一旬",1133,575,236,44,()=>{
                selected=next;cityPreview=world.Cities[next].Owner==player;
                Advance(1);
            },true,world.Month<18);
        }else{
            Btn("march",blocked!=""?blocked:(own?"驻防":"攻打")+id,1133,575,236,44,()=>{
                Act(w=>w.Dispatch(aId,id),unitName+"已向"+id+"出发，推进时间后抵达。","粮草或路线不足");
                if(world.Armies[aId].To!="")Departure();
            },blocked=="",blocked=="");
        }
        if(!own){
            decimal quote=world.PeaceQuote(player,owner);
            Btn("peace","外交交涉 · 求和 "+quote+" 银",1023,629,346,44,()=>Act(w=>w.OfferPeace(player,owner,quote),"停战已生效","国库不足或议和冷却中"),false,!world.Allied(player,owner) && world.ForeignCandidates(player).Contains(owner) && world.PeaceWait(player,owner)==0);
        }
    }
}
