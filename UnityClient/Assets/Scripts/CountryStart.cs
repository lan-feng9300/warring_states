using System.Linq;
using UnityEngine;

public sealed partial class CampaignBoard
{
    string player="Han";
    bool choosingCountry=true;
    string Seat=>world.Nations[player].CapitalCityId;
    string FlagSite=>string.IsNullOrEmpty(Seat)?null:Seat;
    void PlayerFlag(Vector2 foot){
        // The marker sits beside the miniature and leaves the whole city touchable.
        Box("驻地旗杆",foot.x,foot.y-31,3,32,Ink);
        for(int i=0;i<16;i++)
            Box("朱旗",foot.x+3,foot.y-30+i,25-Mathf.Abs(i-8)*1.3f,1.1f,Rgb(193,33,31));
    }
    void ChooseCountry(){
        var start=cfg.Nations.First(n=>n.Id==player);
        Label("择国入局",37,23,370,70,40,cream,true);
        Label("点选任意领土，红旗标出你的开局驻地",401,36,769,50,24,Gold);
        Map();
        Label(StateName(start.Id)+"  ·  "+start.Base+"    "+cfg.Cities.Count(c=>c.Owner==player)+" 城",37,721,700,62,29,cream,true);
        Btn("startCountry","执掌"+StateName(start.Id),1045,727,330,61,()=>{
            choosingCountry=false;
            cfg.Academy.Name=start.Talents[0].Split(' ')[0];
            if(player!="Han"){
                cfg.Academy.PotentialStars=int.Parse(start.Talents[0].Split('·')[1].Trim().TrimEnd('星'));
                cfg.Academy.StartingStars=cfg.Academy.PotentialStars-1;
                cfg.Academy.PupilSkill=cfg.Academy.StartingStars*14;
                cfg.Academy.Potential=cfg.Academy.PotentialStars*14;
            }
            world=new WarringStates.CampaignCore.Campaign(cfg,1011,player);
            selected=Seat;army=player+"1";message="驻地 "+Seat+"  ·  点击地图查看列国。";Draw();
        },true);
    }
}
