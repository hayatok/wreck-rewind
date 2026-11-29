using System;
using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal enum TreeForm { Broadleaf, Conifer, Palm, Flowering, Scrub, Willow, Columnar }

    internal sealed class MapAppearance
    {
        private static readonly Color[] Bricks =
        {
            new Color32(169,102,78,255),new Color32(136,83,66,255),new Color32(183,122,89,255),
            new Color32(143,107,87,255),new Color32(159,88,71,255),new Color32(198,153,111,255),new Color32(117,76,69,255)
        };
        private static readonly Color[] Plasters =
        {
            new Color32(222,206,172,255),new Color32(211,191,168,255),new Color32(196,178,152,255),
            new Color32(174,183,155,255),new Color32(213,159,139,255),new Color32(211,200,185,255)
        };
        private static readonly Color[] Concrete =
        {
            new Color32(192,191,178,255),new Color32(167,180,183,255),new Color32(211,198,174,255),
            new Color32(158,168,173,255),new Color32(204,179,164,255)
        };
        private readonly RealCity map;
        private readonly CityFinish commonWall;
        private readonly CityFinish commonRoad;
        private readonly List<(RealCity.Shape shape,float height)> heightSamples=new();
        public readonly bool Warm, Dry, CanalFronts;
        public readonly float HighLatitude;
        public readonly float Urban;
        public Color Soil => Dry?new Color32(191,152,116,255):Warm?new Color32(156,160,118,255):
            CanalFronts?new Color32(170,158,129,255):new Color32(158,162,135,255);
        public Color Water => Warm?new Color32(53,116,113,255):new Color32(59,116,119,255);
        public Color Stone => CanalFronts?new Color32(171,161,146,255):new Color32(174,172,158,255);
        public Color Trim => Dry?new Color32(234,205,156,255):new Color32(218,210,182,255);
        public Color GroundPlant => Dry?new Color32(138,141,92,255):Warm?new Color32(99,144,87,255):new Color32(122,149,108,255);

        public MapAppearance(RealCity map)
        {
            this.map=map;
            float latitude=(float)Math.Abs(map.Latitude);
            Warm=latitude<25;
            HighLatitude=Mathf.InverseLerp(33,61,latitude);
            Urban=Mathf.Clamp01(map.Buildings.Count/420f);
            var walls=new Dictionary<CityFinish,int>();
            float roadLength=0,settLength=0,dirtLength=0;
            int adobe=0;
            foreach(var building in map.Buildings)
            {
                string material=RealCity.Get(building.Tags,"building:material");
                if(material=="adobe")adobe++;
                string use=RealCity.Get(building.Tags,"building");
                if(use is "roof" or "industrial" or "warehouse")continue;
                float height=RealCity.Number(RealCity.Get(building.Tags,"height"),
                    RealCity.Number(RealCity.Get(building.Tags,"building:levels"),0)*3.12f);
                if(height>=3&&height<=29&&building.Area<1600&&use is not ("church" or "temple" or "cathedral" or "mosque"))
                    heightSamples.Add((building,height));
                var finish=WallTag(material);
                if(finish!=CityFinish.Plain)
                    walls[finish]=walls.TryGetValue(finish,out int old)?old+1:1;
            }
            int most=2;
            commonWall=CityFinish.Plain;
            foreach(var item in walls)
                if(item.Value>most){most=item.Value;commonWall=item.Key;}
            foreach(var road in map.Roads)
            {
                if(road.IsWalkway||road.Width>9.5f)continue;
                float length=0;
                for(int i=1;i<road.Path.Length;i++)
                    if(RealCity.Near((road.Path[i-1]+road.Path[i])*.5f,0))
                        length+=Vector2.Distance(road.Path[i-1],road.Path[i]);
                var finish=RoadTag(road.Surface,false);
                if(finish==CityFinish.Plain)continue;
                roadLength+=length;
                if(finish==CityFinish.Setts)settLength+=length;
                if(finish is CityFinish.Gravel or CityFinish.Soil or CityFinish.Sand)dirtLength+=length;
            }
            float dryGround=0,plantedGround=0;
            int waterways=0;
            foreach(var feature in map.Land)
            {
                if(RealCity.IsDistrict(feature.Tags))continue;
                string natural=RealCity.Get(feature.Tags,"natural");
                if(RealCity.IsWater(feature.Tags))waterways++;
                else if(natural is "bare_rock" or "sand" or "scrub" or "heath")
                    dryGround+=Mathf.Min(feature.Area,28000);
                else if(!RealCity.IsPavedArea(feature.Tags)&&!RealCity.IsSurfaceParking(feature.Tags))
                    plantedGround+=Mathf.Min(feature.Area,28000);
            }
            Dry=latitude<47&&dryGround>Mathf.Max(6000,plantedGround*1.4f)||latitude<40&&adobe>=3||
                dirtLength>Mathf.Max(300,roadLength*.4f)&&map.Trees.Count<24&&plantedGround<18000;
            commonRoad=settLength>Mathf.Max(180,roadLength*.53f)?CityFinish.Setts:CityFinish.Asphalt;
            int attached=0;
            foreach(var building in map.Buildings)
                if(RealCity.Get(building.Tags,"building") is "apartments" or "terrace" or "house")attached++;
            CanalFronts=waterways>=5&&commonRoad==CityFinish.Setts&&attached>map.Buildings.Count*.38f;
        }

        public CityFinish Road(RealCity.Road road)
        {
            CityFinish mapped=RoadTag(road.Surface,road.IsWalkway);
            if(mapped!=CityFinish.Plain)return mapped;
            if(road.Type is "path" or "track" or "bridleway")return Dry?CityFinish.Sand:CityFinish.Gravel;
            if(road.Type=="cycleway")return CityFinish.Asphalt;
            if(road.IsWalkway)return Urban>.43f||road.Type=="steps"?CityFinish.Slabs:CityFinish.Gravel;
            return road.Width>=9||road.Type is "trunk" or "primary" ? CityFinish.Asphalt : commonRoad;
        }

        public Color RoadColor(CityFinish finish)=> finish switch
        {
            CityFinish.Asphalt=>map.Japanese?new Color32(87,94,105,255):new Color32(99,106,108,255),
            CityFinish.Setts=>CanalFronts?new Color32(150,117,99,255):new Color32(141,133,125,255),
            CityFinish.Concrete=>new Color32(170,172,163,255),
            CityFinish.Timber=>new Color32(160,126,95,255),
            CityFinish.Gravel=>new Color32(159,150,132,255),
            CityFinish.Sand=>new Color32(194,158,117,255),
            CityFinish.Soil=>Dry?new Color32(174,137,104,255):new Color32(149,133,104,255),
            CityFinish.Metal=>new Color32(143,157,164,255),
            _=>Stone
        };

        public CityFinish Wall(RealCity.Shape shape,string use,float height,int style)
        {
            CityFinish tag=WallTag(RealCity.Get(shape.Tags,"building:material"));
            if(tag!=CityFinish.Plain)return tag;
            if(use is "warehouse" or "industrial" or "hangar" or "service")
                return style%3==1?CityFinish.Concrete:CityFinish.Metal;
            if(use=="mosque")return CityFinish.Plaster;
            if(use is "church" or "cathedral" or "castle" or "chapel")
                return CanalFronts&&style%3!=1?CityFinish.Brick:CityFinish.Stone;
            if(use is "office" or "commercial"&&height>12)
                return style%5 is 0 or 3?CityFinish.Concrete:CityFinish.Glass;
            if(use=="apartments"&&height>18)
                return style%5 is 0 or 2?CityFinish.Brick:CityFinish.Concrete;
            if(height>31)return style%4==0?CityFinish.Glass:CityFinish.Concrete;
            if(use is "convenience" or "supermarket" or "mall")return style%3==1?CityFinish.Plaster:CityFinish.Concrete;
            if(CanalFronts&&height<29)return style%9==0?CityFinish.Plaster:CityFinish.Brick;
            if(map.Japanese)
                return height<10&&shape.Area<100&&style%4==0?CityFinish.Timber:
                    height>12||style%3==0?CityFinish.Concrete:CityFinish.Plaster;
            if(height<19&&style%3==0&&commonWall is CityFinish.Brick or CityFinish.Stone or CityFinish.Plaster or CityFinish.Timber)
                return commonWall;
            if(Warm||Dry)return style%5==0&&height>10?CityFinish.Concrete:CityFinish.Plaster;
            if(map.European)return height<23?(style%6==0?CityFinish.Stone:CityFinish.Plaster):CityFinish.Concrete;
            return height>15?CityFinish.Concrete:style%4==0?CityFinish.Timber:CityFinish.Brick;
        }

        public Color WallColor(CityFinish finish,int variant)=>finish switch
        {
            CityFinish.Brick=>Bricks[variant%Bricks.Length],
            CityFinish.Plaster=>Plasters[variant%Plasters.Length],
            CityFinish.Stone=>Color.Lerp(Stone,new Color32(194,160,129,255),variant%4*.17f),
            CityFinish.Timber=>Color.Lerp(new Color32(121,97,80,255),new Color32(179,151,116,255),variant%5*.16f),
            CityFinish.Metal=>Color.Lerp(new Color32(126,149,159,255),new Color32(173,168,146,255),variant%5*.15f),
            CityFinish.Glass=>Color.Lerp(new Color32(100,141,154,255),new Color32(149,172,163,255),variant%6*.14f),
            _=>Concrete[variant%Concrete.Length]
        };

        public (CityFinish finish,Color color) Roof(RealCity.Shape shape,string roof,CityFinish wall,int variation)
        {
            string material=RealCity.Get(shape.Tags,"roof:material");
            if(material is "metal" or "copper" or "tin" or "zinc" or "eternit"||material==""&&wall==CityFinish.Metal)
                return (CityFinish.Metal,material=="copper"?new Color32(106,142,132,255):new Color32(132,151,158,255));
            if(material is "concrete" or "gravel" or "bitumen" or "asphalt"||material==""&&(roof is "" or "flat"))
            {
                CityFinish finish=material=="gravel"||material==""&&variation%4==0?CityFinish.Gravel:
                    material=="asphalt"||material=="bitumen"||material==""&&variation%4==2?CityFinish.Asphalt:CityFinish.Concrete;
                Color dark=Dry?new Color32(166,142,115,255):new Color32(114,131,145,255);
                Color pale=Dry?new Color32(199,175,136,255):new Color32(180,179,168,255);
                return (finish,Color.Lerp(dark,pale,.25f+variation%6*.13f));
            }
            if(material is "slate" or "stone"||map.Japanese&&material=="")
                return (CityFinish.RoofTile,new Color32(98,118,133,255));
            if(material is "tiles" or "roof_tiles" or "clay"||Warm||Dry||variation%4!=2)
                return (CityFinish.RoofTile,Color.Lerp(new Color32(145,101,88,255),new Color32(173,114,82,255),variation%4*.24f));
            return (CityFinish.RoofTile,new Color32(110,123,135,255));
        }

        public float InferredHeight(RealCity.Shape building,string use)
        {
            float area=Mathf.Sqrt(Mathf.Max(1,building.Area));
            float guess=use switch
            {
                "church" or "temple" or "mosque" or "cathedral"=>Mathf.Clamp(area*.57f,7,23),
                "garage" or "shed" or "roof"=>3.1f,
                "house" or "detached" or "terrace"=>CanalFronts?10.1f:Dry?5.4f:Warm?6.5f:7.3f,
                "apartments"=>Mathf.Clamp(8+area*.29f,9.0f,24),
                "office"=>Mathf.Clamp(8+area*.43f,10,36),
                "convenience"=>4.35f,
                "supermarket"=>Mathf.Clamp(4.6f+area*.095f,4.9f,9.8f),
                "mall"=>Mathf.Clamp(9.6f+area*.14f,10.3f,23),
                "industrial" or "warehouse" or "hangar"=>8.3f,
                _=>Mathf.Clamp((Dry?4.4f:Warm?5.1f:5.7f)+area*(Dry?.136f:Warm?.190f:.261f),4.9f,Dry?11.8f:Warm?15:21)
            };
            if(use is "church" or "temple" or "mosque" or "cathedral" or "roof" or "industrial" or "garage" or
                "convenience" or "supermarket" or "mall")return guess;
            float sum=0,weight=0;
            int count=0;
            foreach(var sample in heightSamples)
            {
                float range=(sample.shape.Center-building.Center).sqrMagnitude;
                if(range>75*75||sample.shape.Area>building.Area*3||sample.shape.Area<building.Area*.33f)continue;
                float strength=1f/(1+range*.00065f);
                sum+=Mathf.Clamp(sample.height,guess*.56f,guess*1.76f)*strength;
                weight+=strength;count++;
            }
            return count>=3?Mathf.Lerp(guess,sum/weight,Mathf.Min(.62f,count*.09f)):guess;
        }

        public TreeForm Tree(Dictionary<string,string> tags,int variant,bool natural)
        {
            string genus=RealCity.Get(tags,"genus").ToLowerInvariant();
            string species=RealCity.Get(tags,"species").ToLowerInvariant();
            string taxon=RealCity.Get(tags,"taxon");
            string leaf=RealCity.Get(tags,"leaf_type");
            if(taxon=="Arecaceae"||genus is "phoenix" or "washingtonia" or "cocos" or "areca" or "livistona" or "trachycarpus"||
                species.StartsWith("phoenix ")||species.StartsWith("washingtonia ")||species.StartsWith("cocos "))return TreeForm.Palm;
            if(genus=="prunus"||species.StartsWith("prunus "))return TreeForm.Flowering;
            if(genus=="salix"||species.StartsWith("salix "))return TreeForm.Willow;
            if(species.StartsWith("populus nigra")||species.StartsWith("cupressus sempervirens"))return TreeForm.Columnar;
            if(leaf=="needleleaved"||genus is "pinus" or "picea" or "abies" or "cedrus" or "thuja" or "cupressus"||
                leaf=="mixed"&&variant%3==0)return TreeForm.Conifer;
            if(leaf=="broadleaved")return TreeForm.Broadleaf;
            if(Dry&&natural&&variant%3!=0)return TreeForm.Scrub;
            if(Warm&&variant%3==0)return TreeForm.Palm;
            if(map.Japanese&&!natural&&variant%9==0)return TreeForm.Flowering;
            if(HighLatitude>.45f&&variant%(natural?3:9)==0)return TreeForm.Conifer;
            if(!natural&&variant%7==1)return TreeForm.Columnar;
            return TreeForm.Broadleaf;
        }

        internal bool IsOldFront(CityFinish wall,float span,float height)=> height<26&&span<12&&
            (CanalFronts||map.European&&wall is CityFinish.Stone or CityFinish.Plaster or CityFinish.Brick);

        private static CityFinish WallTag(string value)=>value switch
        {
            "brick" or "bricks"=>CityFinish.Brick,
            "stone" or "sandstone" or "limestone" or "granite" or "marble"=>CityFinish.Stone,
            "wood" or "timber" or "bamboo" or "half-timbered"=>CityFinish.Timber,
            "plaster" or "stucco" or "adobe"=>CityFinish.Plaster,
            "concrete" or "cement"=>CityFinish.Concrete,
            "metal" or "steel" or "copper"=>CityFinish.Metal,
            "glass"=>CityFinish.Glass,
            _=>CityFinish.Plain
        };

        internal static CityFinish RoadTag(string value,bool walkway)=>value switch
        {
            "asphalt" or "chipseal"=>CityFinish.Asphalt,
            "concrete" or "concrete:plates" or "concrete:lanes"=>CityFinish.Concrete,
            "sett" or "cobblestone" or "brick" or "unhewn_cobblestone" or "granite"=>CityFinish.Setts,
            "paving_stones" or "paving_stones:30" or "paved"=>walkway?CityFinish.Slabs:CityFinish.Setts,
            "wood" or "woodchips"=>CityFinish.Timber,
            "gravel" or "fine_gravel" or "compacted" or "pebblestone" or "rock"=>CityFinish.Gravel,
            "ground" or "earth" or "dirt" or "unpaved" or "grass" or "mud"=>CityFinish.Soil,
            "sand"=>CityFinish.Sand,
            "metal"=>CityFinish.Metal,
            _=>CityFinish.Plain
        };
    }
}
