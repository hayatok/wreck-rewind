using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private readonly List<(Vector2 Start,Vector2 End,float Edge)> surveySideStreets = new();
        public Target CommissionStore { get; private set; }
        private static readonly string[][] OpeningSigns =
        {
            new[]{"染物","仕立","茶舗","織物"},
            new[]{"研磨","機械","板金","工具"},
            new[]{"荷受","保管","木箱","倉庫"},
            new[]{"船具","網店","修繕","金物"}
        };

        private FrontageStyle LocalFrontageStyle => District.Layout switch
        {
            0=>FrontageStyle.DyeShop,1=>FrontageStyle.RepairShop,
            2=>FrontageStyle.BrickDepot,_=>FrontageStyle.MarineShop
        };

        private string OpeningSign(int block,int slot) => OpeningSigns[District.Layout][block+slot/2];

        private void BuildFrontages()
        {
            switch(District.Layout)
            {
                case 0:
                    PlaceFrontage(19,-1,new(5.15f,3.15f),5.1f,FrontageStyle.DyeShop,Commission.StoreName(0),true);
                    PlaceFrontage(30,1,new(3.55f,2.60f),3.6f,FrontageStyle.DyeShop,"反物");
                    PlaceFrontage(55,-1,new(3.75f,2.80f),3.9f,FrontageStyle.DyeShop,"仕立屋");
                    break;
                case 1:
                    PlaceFrontage(30,1,new(5.35f,3.75f),5.0f,FrontageStyle.RepairShop,Commission.StoreName(1),true);
                    PlaceFrontage(45,-1,new(3.95f,3.05f),3.7f,FrontageStyle.RepairShop,"部品庫");
                    PlaceFrontage(79,1,new(4.20f,2.95f),3.9f,FrontageStyle.RepairShop,"整備工場");
                    break;
                case 2:
                    PlaceFrontage(19,1,new(5.25f,3.45f),5.1f,FrontageStyle.BrickDepot,Commission.StoreName(2),true);
                    PlaceFrontage(33,-1,new(3.75f,2.50f),3.6f,FrontageStyle.BrickDepot,"荷受所");
                    PlaceFrontage(32,1,new(3.95f,2.65f),3.8f,FrontageStyle.BrickDepot,"保管庫");
                    break;
                case 3:
                    PlaceFrontage(19,-1,new(4.60f,3.05f),4.95f,FrontageStyle.MarineShop,Commission.StoreName(3),true);
                    PlaceFrontage(32,1,new(3.80f,2.55f),3.85f,FrontageStyle.MarineShop,"修繕所");
                    break;
            }
        }

        private void PlaceFrontage(float along,int firstSide,Vector2 half,float height,FrontageStyle style,string sign,bool commission=false)
        {
            // Slide along the actual road when a fixed lot would cover a neighboring street or building.
            foreach(int side in new[]{firstSide,-firstSide})
            foreach(float shift in new[]{0f,5f,-5f,10f,-10f,15f,-15f,21f,-21f})
            {
                float station=Mathf.Clamp(Survey.FirstStation+along+shift,Survey.FirstStation+3f,Survey.LastStation-3f);
                Vector2 edge=Survey.Sample(station,out Vector2 streetAxis);
                Vector2 outward=Driving.Rotate(streetAxis,90)*side;
                foreach(float setback in new[]{2.6f,5.3f,8.1f})
                {
                    Vector2 center=edge+outward*(Survey.Width*.5f+half.y+setback);
                    if(!FrontageFits(center,outward,half+new Vector2(.65f,.95f)))continue;
                    float angle=Vector2.SignedAngle(Vector2.up,outward);
                    var body=Add(Kind.Shop,To(center),half,height,District.Rotation+angle,null,style,sign);
                    if(commission)CommissionStore=body;
                    BuildFrontagePaving(body,style,To(edge+outward*(Survey.Width*.5f+.54f)));
                    return;
                }
            }
        }

        private bool FrontageFits(Vector2 center,Vector2 forward,Vector2 half)
        {
            Vector2 across=Driving.Rotate(forward,-90);
            for(int row=-1;row<=1;row++)
            for(int col=-1;col<=1;col++)
            {
                Vector2 p=center+across*(col*half.x)+forward*(row*half.y);
                if(OnArcadeStreet(p)||InWorksite(p,6.4f)||Survey.Within(p,Survey.Width*.5f+1.4f))return false;
                foreach(var lane in surveySideStreets)
                {
                    Vector2 edge=lane.End-lane.Start;
                    if(edge.sqrMagnitude<.04f)continue;
                    float along=Mathf.Clamp01(Vector2.Dot(p-lane.Start,edge)/edge.sqrMagnitude);
                    if((p-lane.Start-edge*along).sqrMagnitude<lane.Edge*lane.Edge)return false;
                }
            }

            Vector2 world=To(center),axis=To(forward),cross=To(across);
            foreach(var existing in Targets)
            {
                Vector2 delta=existing.Position-world;
                Vector2 extent=existing.Half+Vector2.one*.78f;
                float limit=extent.magnitude+half.magnitude;
                if(delta.sqrMagnitude>limit*limit)continue;
                Vector2 existingRight=Driving.Rotate(Vector2.right,existing.Angle);
                Vector2 existingForward=Driving.Rotate(Vector2.up,existing.Angle);
                if(Separates(cross,delta,cross,axis,half,existingRight,existingForward,extent)||
                   Separates(axis,delta,cross,axis,half,existingRight,existingForward,extent)||
                   Separates(existingRight,delta,cross,axis,half,existingRight,existingForward,extent)||
                   Separates(existingForward,delta,cross,axis,half,existingRight,existingForward,extent))continue;
                return false;
            }
            return true;
        }

        private static bool Separates(Vector2 test,Vector2 delta,Vector2 right,Vector2 forward,Vector2 half,
            Vector2 otherRight,Vector2 otherForward,Vector2 otherHalf)
        {
            float size=Mathf.Abs(Vector2.Dot(test,right))*half.x+Mathf.Abs(Vector2.Dot(test,forward))*half.y;
            float other=Mathf.Abs(Vector2.Dot(test,otherRight))*otherHalf.x+Mathf.Abs(Vector2.Dot(test,otherForward))*otherHalf.y;
            return Mathf.Abs(Vector2.Dot(test,delta))>size+other;
        }

        private void BuildFrontagePaving(Target target,FrontageStyle style,Vector2 streetEdge)
        {
            Vector2 right=Driving.Rotate(Vector2.right,target.Angle),forward=Driving.Rotate(Vector2.up,target.Angle);
            Vector2 center=target.Position;
            float width=target.Half.x*2+.90f,depth=target.Half.y;
            Color paving=FrontageModel.Paving(style);
            Strip(center-forward*(depth+1.26f),center+forward*(depth+.6f),right,width+.30f,.012f,
                StreetPalette.Ink*1.45f);
            Strip(center-forward*(depth+1.08f),center+forward*(depth+.49f),right,width,.023f,paving);
            for(float x=-width*.5f+.20f;x<width*.5f;x+=style==FrontageStyle.RepairShop?1.56f:.87f)
            {
                Vector2 seam=center+right*x-forward*depth;
                Strip(seam-forward*1.02f,seam+forward*.28f,right,.055f,.027f,paving*.72f);
            }
            Vector2 curb=center-forward*(depth+1.07f);
            Strip(curb-right*width*.49f,curb+right*width*.49f,forward,.105f,.031f,paving*1.28f);
            float apron=style switch
            {
                FrontageStyle.DyeShop=>2.1f,
                FrontageStyle.RepairShop=>3.75f,
                FrontageStyle.BrickDepot=>4.1f,
                _=>1.85f
            };
            bool pedestrian=style==FrontageStyle.DyeShop||style==FrontageStyle.MarineShop;
            float entrance=width*(pedestrian?.31f:.47f);
            ground.Quad(XYZ(streetEdge-right*apron,.015f),XYZ(curb-right*entrance,.015f),
                XYZ(curb+right*entrance,.015f),XYZ(streetEdge+right*apron,.015f),paving*.86f);

            float walk=Vector2.Distance(streetEdge,curb);
            float spacing=pedestrian?.77f:1.52f;
            for(float step=spacing;step<walk-.23f;step+=spacing)
            {
                float ratio=step/walk;
                Vector2 seam=Vector2.Lerp(streetEdge,curb,ratio);
                float span=Mathf.Lerp(apron,entrance,ratio)*1.96f;
                Strip(seam-forward*.035f,seam+forward*.035f,right,span,.020f,paving*.68f);
            }
            if(style!=FrontageStyle.RepairShop)return;
            for(int side=-1;side<=1;side+=2)
            {
                Vector2 start=curb+right*side*(width*.5f-.3f);
                Strip(start,start+forward*1.23f,right,.13f,.034f,StreetPalette.Ochre*.68f);
            }
        }
    }
}
