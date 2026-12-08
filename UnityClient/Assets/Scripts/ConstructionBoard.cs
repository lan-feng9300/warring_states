using System;
using System.Linq;
using UnityEngine;
using WarringStates.CampaignCore;

public sealed partial class CampaignBoard
{
    static string Tier(City c)=>$"{c.CityLevel}级"+new[]{"小邑","重镇","雄城"}[c.CityLevel-1];
    static string CityKind(City c)=>c.Site.Type switch {"Farm"=>"农城","Market"=>"商城","Fort"=>"军镇","Pass"=>"关隘",_=>"都城"};
    static string LandmarkName(Landmark l)=>l switch {Landmark.Palace=>"王宫",Landmark.Academy=>"太学",Landmark.DrillGround=>"大校场",_=>"驰道"};
    static string Benefit(string key,decimal value)=>key switch {
        "Farm"=>$"基准粮产 +{value:0%}", "Market" or "Capital"=>$"基准税收 +{value:0%}", "Fort"=>$"驻军训练 +{value:0%}",
        "Pass"=>$"城门耐久 +{value:0}", "Palace"=>$"年度稳定 +{value:0}", "Academy"=>$"导师倍率 +{value:0.00}",
        "DrillGround"=>$"本土康复 +{value:0%}", _=>$"官道耗时 −{value:0%}"};
    string CityBenefit(City c){
        string key=c.Site.Type;
        string current=key=="Pass"?$"城门耐久 {world.GateHp(c)}":Benefit(key,world.Effect(key,c.CityLevel));
        return c.CityLevel==3?current+"  ·  已至雄城":current+"\n下级增量   "+Benefit(key,world.Effect(key,c.CityLevel+1)-world.Effect(key,c.CityLevel));
    }
    void Progress(Project project,float x,float y,float width){
        Box("工期",x,y,width,28,Field);
        Box("已完成",x,y+25,width*(project.Months-project.Left)/project.Months,3,Gold);
        Label($"营造中（剩 {project.Left} 月）",x,y,width,24,16,cream,true,TextAnchor.MiddleCenter);
    }
    void BuildButton(string site,Landmark? landmark,float x,float y,float width){
        var q=world.QuoteProject(player,site,landmark);
        var project=world.Nations[player].ActiveProjects.FirstOrDefault(p=>p.Site==site && p.Landmark==landmark);
        string reason=world.Month>=18?"本局已结束":q.reason;
        string action=landmark.HasValue?"升建":"扩建城池";
        string title=project!=null?$"营造中（剩 {project.Left} 月）":q.cost==0?reason:
            reason!=""?$"{action} · {reason}":$"{action} · {q.cost} 银 / {q.months} 月";
        Btn(landmark.HasValue?"build"+landmark:"expand"+site,title,x,y,width,44,
            ()=>Act(w=>w.StartProject(player,site,landmark),$"已开工，库银 −{q.cost}，工期 {q.months} 个月。","未能开工，请查看营造条件。"),true,reason=="");
    }
    bool insideCapital, wardOpen;
    Landmark selectedWard=Landmark.Palace;
    void EnterCapital()=>EnterCity(Seat);
    void EnterCity(string id){
        selected=id;insideCapital=true;wardOpen=false;Draw();
    }
    void LeaveCity(){
        insideCapital=false;
        if(tab==0)Inspect(selected);else Draw();
    }
    void TownHome(City city){
        string type=city.Site.Type;
        bool royal=type=="Capital" && world.Nations[city.Owner].CapitalCityId==city.Site.Id;
        if(royal){
            var panorama=Rect("都城全景",24,138,1392,565).gameObject.AddComponent<CapitalPanorama>();
            panorama.Nation=world.Nations[city.Owner];
            panorama.Atlas=Resources.Load<Texture2D>("FieldArt/capital-panorama");
            panorama.raycastTarget=false;
        }else{
            string asset=type=="Capital"?"Market":type;
            var scene=Paint("town-"+asset,24,138,1392,565);
            scene.uvRect=new UnityEngine.Rect(0,1-city.CityLevel/3f+.003f,1,1/3f-.006f);
        }
        Btn("returnCity",tab==5?"‹ 疆域":"‹ 地图",42,154,119,43,LeaveCity);
        Box("城志",24,604,1392,99,new Color(.07f,.11f,.10f,.91f));
        Label(city.Site.Id+"  ·  "+CityKind(city),48,609,390,45,33,cream,true);
        Label(StateName(city.Owner)+"   /   "+Tier(city)+"   /   居民 "+city.People.ToString("N0"),49,654,555,35,21,Gold);
        Label(CityBenefit(city),620,615,397,80,20,cream);
        if(city.Owner==player)BuildButton(city.Site.Id,null,1039,631,349);
        else Btn("cityIntel","查看军情",1080,631,308,44,()=>{tab=0;LeaveCity();});
    }
    void NationalTerritory(){
        Paint("terrain",24,138,1392,565);
        Label(names[player]+"国疆域",55,156,400,56,36,Ink,true);
        if(world.Nations[player].IsEliminated){Label("国祚已终",588,340,323,64,38,Red,true);return;}
        int mapStart=page.childCount;
        var capital=new Vector2(720,419);
        var holdings=cfg.Cities.Where(c=>c.Id==Seat || world.Cities[c.Id].Owner==player).ToArray();
        float fit=Mathf.Min(2.7f,holdings.Min(c=>534f/Mathf.Max(1,Mathf.Abs(c.X-nodes[Seat].x))),
            holdings.Min(c=>190f/Mathf.Max(1,Mathf.Abs(c.Y-nodes[Seat].y))));
        Vector2 Position(string id)=>capital+(nodes[id]-nodes[Seat])*fit;
        bool Visible(string id)=>id==Seat || world.Cities[id].Owner==player;
        foreach(var edge in cfg.Roads){
            if(!Visible(edge[0]) || !Visible(edge[1]))continue;
            Vector2 a=Position(edge[0]),delta=Position(edge[1])-a;
            bool paved=world.IsImperialRoad(player,edge[0],edge[1]);
            int steps=paved?1:Mathf.CeilToInt(delta.magnitude/18);
            for(int i=0;i<steps;i++){
                var point=a+delta*i/steps;
                Box("道路",point.x,point.y,delta.magnitude/steps*(paved?1:.68f),paved?6:3,Ochre)
                    .localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            }
        }
        foreach(var site in world.Cities.Values){
            string id=site.Site.Id;
            if(!Visible(id))continue;
            var at=Position(id);
            bool seat=id==Seat;
            float width=seat?266:112+14*site.CityLevel;
            var icon=CityPiece(site.Site.Type,at.x-width/2,at.y-width*.66f,width,width*.82f);
            Action inspect=()=>EnterCity(id);
            if(id==FlagSite)PlayerFlag(at+new Vector2(width*.31f,-width*.51f));
            Control(seat?"capitalCity":"holding"+id,icon,inspect,true);
            Btn(seat?"enterCapital":"holdingLabel"+id,seat?(site.Owner==player?"都城 · "+Seat: Seat+" · "+names[site.Owner]+"占领"):names[id],
                at.x-(seat?98:67),at.y+width*.16f,seat?196:134,44,inspect,seat);
        }
        if(!deferConquest && conquestCity!=null && Visible(conquestCity)){
            var point=Position(conquestCity);
            var viewport=Rect("疆域画框",24,138,1392,565);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var layer=Rect("新土入版图",-24,-138,1440,810,viewport);
            int count=page.childCount-mapStart-1;
            for(int i=0;i<count;i++)page.GetChild(mapStart).SetParent(layer,false);
            var wash=Rect("疆域染墨",point.x-110,point.y-110,220,220,layer).gameObject.AddComponent<RealmWash>();
            wash.raycastTarget=false;wash.color=RealmColor(player);wash.transform.SetAsFirstSibling();
            var seal=Box("朱砂印",point.x-108,point.y-102,216,52,Red);
            seal.SetParent(layer,false);seal.localRotation=Quaternion.Euler(0,0,5);
            var words=Label(conquestSeal,0,0,216,52,29,Paper,true,TextAnchor.MiddleCenter);
            words.rectTransform.SetParent(seal,false);
            StartCoroutine(FocusConquest(layer,point,seal,wash));
            Btn("skipConquest","收印",1255,150,134,42,Draw);
            conquestCity=null;
        }
    }
    void CapitalHome(){
        var nation=world.Nations[player];
        if(selected!=Seat || nation.IsEliminated){TownHome(world.Cities[selected]);return;}
        const float x=24,y=138,width=1392;
        var view=Rect(Seat+"城郭",x,y,width,565).gameObject.AddComponent<CapitalPanorama>();
        view.Nation=nation;
        view.Atlas=Resources.Load<Texture2D>("FieldArt/capital-panorama");
        view.raycastTarget=false;
        var blank=Box("全景空白",24,138,1392,565,Color.clear);
        Control("blankCity",blank.GetComponent<UnityEngine.UI.Image>(),()=>{wardOpen=false;Draw();},true);
        Btn("returnCapital",tab==5?"‹ 疆域":"‹ 地图",41,149,110,41,LeaveCity);
        for(int i=0;i<CapitalPanorama.Wards.Length;i++){
            var ward=CapitalPanorama.Wards[i];
            float left=x+width*CapitalPanorama.Limits[i];
            float span=width*(CapitalPanorama.Limits[i+1]-CapitalPanorama.Limits[i]);
            Action select=()=>{selectedWard=ward;wardOpen=true;Draw();};
            var hit=Box("坊区",left+span*.16f,y+165,span*.68f,155,Color.clear);
            Control("district"+ward,hit.GetComponent<UnityEngine.UI.Image>(),select,true);
            Btn("ward"+ward,LandmarkName(ward)+" · "+nation.CapitalLandmarks[ward]+"级",left+(span-150)/2,542,150,41,select,selectedWard==ward);
        }
        if(!wardOpen)return;
        int level=nation.CapitalLandmarks[selectedWard];
        var project=nation.ActiveProjects.FirstOrDefault(p=>p.Landmark==selectedWard);
        var card=Box("营造诏",1022,151,376,272,Paper);
        card.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
        Label(LandmarkName(selectedWard)+" · "+level+"级",1044,161,275,43,27,Ink,true);
        Btn("closeWard","×",1327,161,49,38,()=>{wardOpen=false;Draw();});
        Label("当前  "+Benefit(selectedWard.ToString(),world.Effect(selectedWard.ToString(),level)),1044,218,330,36,21,Ink);
        Label(level==3?"已至最高阶":"下级  "+Benefit(selectedWard.ToString(),world.Effect(selectedWard.ToString(),level+1)),1044,260,330,37,20,Teal);
        if(project!=null)Progress(project,1044,306,326);
        else if(level<3){
            var quote=world.QuoteProject(player,Seat,selectedWard);
            int last=world.Month+quote.months-1;
            string cost=nation.Silver>=quote.cost?$"开工余银 {nation.Silver-quote.cost:N0}":$"尚缺 {quote.cost-nation.Silver:N0} 银";
            Label($"{cost}  ·  {last/12+1} 年 {last%12+1} 月底竣工",1044,306,326,31,17,Ink);
        }
        BuildButton(Seat,selectedWard,1044,355,326);
    }
}
