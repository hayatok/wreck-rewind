using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class RealCity
    {
        public const float Radius=400;
        private const double MetresPerDegree=111195;
        private static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
        private static readonly Dictionary<string,float> RoadWidths=new()
        {
            ["motorway"]=15, ["trunk"]=14, ["primary"]=13, ["secondary"]=11, ["tertiary"]=8.5f,
            ["residential"]=6.4f, ["unclassified"]=6, ["living_street"]=5, ["service"]=4,
            ["pedestrian"]=5, ["footway"]=2.4f, ["path"]=1.7f, ["steps"]=2, ["cycleway"]=2.3f, ["track"]=3.5f,
            ["motorway_link"]=7, ["trunk_link"]=7, ["primary_link"]=6, ["secondary_link"]=5,
            ["tertiary_link"]=5, ["bridleway"]=2.2f, ["busway"]=6
        };

        internal sealed class Road
        {
            public Vector2[] Path;
            public long[] Nodes;
            public float Width;
            public string Name, Type, Surface, Sidewalk, LeftWalk, RightWalk, Footway;
            public string WalkSurface, LeftWalkSurface, RightWalkSurface;
            public float WalkWidth, LeftWalkWidth, RightWalkWidth;
            public int OneWay, Lanes;
            public bool LaneMarkings, Bridge, Covered, MeasuredWidth;
            public bool IsWalkway => Type is "pedestrian" or "path" or "footway" or "steps" or "cycleway" or "bridleway";
            public float SidewalkWidth(int side)
            {
                float width=side<0?LeftWalkWidth:RightWalkWidth;
                return width>0?width:WalkWidth>0?WalkWidth:Mathf.Clamp(Width*.20f,.77f,1.48f);
            }
            public string SidewalkSurface(int side)
            {
                string surface=side<0?LeftWalkSurface:RightWalkSurface;
                return string.IsNullOrEmpty(surface)?WalkSurface:surface;
            }
            public bool HasSidewalk(int side,bool builtUp)
            {
                string tagged=side<0?LeftWalk:RightWalk;
                if(tagged is "yes" or "both")return true;
                if(tagged is "no" or "separate")return false;
                return Sidewalk switch
                {
                    "both" or "yes"=>true,
                    "left"=>side<0,
                    "right"=>side>0,
                    "no" or "none" or "separate"=>false,
                    _=>builtUp&&Type is not ("motorway" or "motorway_link" or "track" or "trunk_link")
                };
            }
        }
        internal sealed class Shape
        {
            public long Id;
            public Vector2[] Rim;
            public Vector2[][] Holes;
            public Dictionary<string,string> Tags, Tenant;
            public Vector2 Center;
            public float Area;
            public string Landmark, SiteForm;
            public int Importance;
        }
        internal sealed class Pin
        {
            public long Id;
            public Vector2 At;
            public Dictionary<string,string> Tags;
            public string Name => Label(Tags);
        }
        private sealed class Way
        {
            public long Id;
            public long[] Nodes;
            public Vector2[] Points;
            public Dictionary<string,string> Tags;
        }
        public readonly List<Road> Roads=new();
        public readonly List<Shape> Buildings=new(), Parts=new(), Land=new(), Landmarks=new();
        public readonly List<Pin> Signals=new(), Crossings=new(), Trees=new(), Places=new(), StreetFixtures=new();
        public readonly List<Vector2[]> Waterways=new();
        public readonly List<(Vector2[] points,Dictionary<string,string> tags)> TreeLines=new();
        public readonly Dictionary<long,long[]> BuildingParts=new();
        public readonly double Latitude,Longitude;
        public readonly string Name, Key;
        public bool Japanese => Latitude>=24&&Latitude<=46&&Longitude>=123&&Longitude<=148;
        public bool European => Latitude>=36&&Latitude<=71&&Longitude>=-25&&Longitude<=43;

        private RealCity(double latitude,double longitude,string name)
        {
            Latitude=latitude; Longitude=longitude;
            Key=latitude.ToString("F5",Invariant)+","+longitude.ToString("F5",Invariant);
            Name=string.IsNullOrWhiteSpace(name)?Key:name.Trim();
        }

        public static bool Coordinates(string value,out double lat,out double lon)
        {
            lat=lon=0;
            value=(value??"").Trim();
            if(Uri.TryCreate(value,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" &&
                (uri.Host=="openstreetmap.org"||uri.Host=="www.openstreetmap.org"))
            {
                var map=Regex.Match(uri.Fragment,@"(?:^#|&)map=\d+/(?<lat>[-\d.]+)/(?<lon>[-\d.]+)");
                if(map.Success)value=map.Groups["lat"].Value+","+map.Groups["lon"].Value;
                else
                {
                    var marker=Regex.Match(uri.Query,@"(?:\?|&)mlat=(?<at>[-\d.]+)");
                    var meridian=Regex.Match(uri.Query,@"(?:\?|&)mlon=(?<at>[-\d.]+)");
                    if(marker.Success&&meridian.Success)value=marker.Groups["at"].Value+","+meridian.Groups["at"].Value;
                }
            }
            var pieces=value.Split(new[]{',','，',' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            return pieces.Length==2&&double.TryParse(pieces[0],NumberStyles.Float,Invariant,out lat)&&
                double.TryParse(pieces[1],NumberStyles.Float,Invariant,out lon)&&
                double.IsFinite(lat)&&double.IsFinite(lon)&&Math.Abs(lat)<=85&&Math.Abs(lon)<=180;
        }

        public static string Query(double lat,double lon)
        {
            double dy=(Radius+30)/MetresPerDegree;
            double dx=dy/Math.Cos(lat*Math.PI/180);
            string bbox=string.Format(Invariant,"{0:F7},{1:F7},{2:F7},{3:F7}",lat-dy,
                Math.Max(-180,lon-dx),lat+dy,Math.Min(180,lon+dx));
            var selectors=new[]{
                "way[\"highway\"]","way[\"area:highway\"]","nwr[\"building\"]","way[\"building:part\"]",
                "way[\"railway\"~\"^(rail|tram|light_rail|subway|narrow_gauge|monorail)$\"]",
                "node[\"railway\"~\"^(station|halt|tram_stop|stop|crossing|level_crossing|tram_level_crossing)$\"]",
                "nwr[\"natural\"~\"^(water|wood|tree|tree_row|scrub|heath|sand|bare_rock|grassland|wetland|shingle|beach)$\"]",
                "way[\"waterway\"~\"^(river|canal|stream)$\"]",
                "nwr[\"leisure\"~\"^(park|garden|pitch|playground|dog_park)$\"]",
                "nwr[\"landuse\"~\"^(forest|grass|meadow|cemetery|recreation_ground|orchard|vineyard|allotments|commercial|retail|residential|industrial)$\"]",
                "nwr[\"tourism\"~\"^(attraction|museum|artwork|viewpoint)$\"]","nwr[\"historic\"]",
                "nwr[\"man_made\"~\"^(tower|lighthouse|water_tower|obelisk)$\"]",
                "node[\"highway\"~\"^(traffic_signals|crossing|bus_stop)$\"]","nwr[\"shop\"]",
                "nwr[\"amenity\"~\"^(restaurant|cafe|bar|fast_food|marketplace|library|school|place_of_worship|pharmacy|parking)$\"]",
                "node[\"amenity\"~\"^(bench|vending_machine|post_box|waste_basket|bicycle_parking|parcel_locker|telephone)$\"]",
                "nwr[\"office\"][\"name\"]"
            };
            return "[out:xml][timeout:22];("+string.Concat(selectors.Select(item=>item+"("+bbox+");"))+");out geom;";
        }

        public static RealCity Parse(string xml,double lat,double lon,string name)
        {
            using var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings
                {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=28_000_000});
            var root=XDocument.Load(reader).Root;
            if(root==null||root.Name!="osm"||root.Element("remark")!=null)
                throw new InvalidDataException("地図の応答が不完全です。");
            var city=new RealCity(lat,lon,name);
            double scale=MetresPerDegree*Math.Cos(lat*Math.PI/180);
            var nodePositions=new Dictionary<long,Vector2>();
            var ways=new Dictionary<long,Way>();
            foreach(var element in root.Elements("node"))
            {
                if(!Point(element,out var at))continue;
                long id=Id(element);
                nodePositions[id]=at;
                if(!Near(at,0)||!element.Elements("tag").Any())continue;
                var pin=new Pin{Id=id,At=at,Tags=Tags(element)};
                city.ReadRailPin(pin);
                switch(Get(pin.Tags,"highway"))
                {
                    case "traffic_signals":city.Signals.Add(pin);break;
                    case "crossing":city.Crossings.Add(pin);break;
                }
                if(Get(pin.Tags,"natural")=="tree")city.Trees.Add(pin);
                if(Get(pin.Tags,"highway")=="bus_stop"||Get(pin.Tags,"amenity") is
                    "bench" or "vending_machine" or "post_box" or "waste_basket" or "bicycle_parking" or
                    "parcel_locker" or "telephone")city.StreetFixtures.Add(pin);
                if(pin.Name.Length>0&&ImportanceOf(pin.Tags)>0||TenantPriority(pin.Tags)>0)city.Places.Add(pin);
            }
            foreach(var element in root.Elements("way"))
            {
                var way=ReadWay(element);
                if(way.Points.Length>=2)ways[way.Id]=way;
            }
            var outlinesInRelations=new HashSet<long>();
            foreach(var relation in root.Elements("relation"))
            {
                var tags=Tags(relation);
                if(Get(tags,"type")=="building")
                {
                    var members=relation.Elements("member").Where(item=>(string)item.Attribute("type")=="way").ToArray();
                    var parts=members.Where(item=>(string)item.Attribute("role")=="part")
                        .Select(item=>(long?)item.Attribute("ref")??0).Where(id=>id!=0).ToArray();
                    foreach(var member in members.Where(item=>(string)item.Attribute("role")=="outline"))
                    {
                        long id=(long?)member.Attribute("ref")??0;
                        if(id!=0&&parts.Length>0)city.BuildingParts[id]=parts;
                    }
                    continue;
                }
                if(Get(tags,"type")!="multipolygon"||(!tags.ContainsKey("building")&&!IsLand(tags)&&ImportanceOf(tags)==0&&TenantPriority(tags)==0))
                    continue;
                var outer=new List<Way>();
                var inner=new List<Way>();
                foreach(var member in relation.Elements("member"))
                {
                    if((string)member.Attribute("type")!="way")continue;
                    long id=(long?)member.Attribute("ref")??0;
                    if(!ways.TryGetValue(id,out var way))way=ReadWay(member);
                    if(way.Points.Length<2)continue;
                    if((string)member.Attribute("role")=="inner")inner.Add(way);
                    else if((string)member.Attribute("role") is "outer" or "")outer.Add(way);
                }
                var holes=Join(inner).ToArray();
                foreach(var rim in Join(outer))
                {
                    if(!KeepShape(rim,Id(relation),tags,holes.Where(h=>Inside(rim,h[0])).ToArray()))continue;
                    foreach(var part in outer)outlinesInRelations.Add(part.Id);
                }
            }
            foreach(var way in ways.Values)
            {
                var tags=way.Tags;
                city.ReadRailTrack(way);
                string type=Get(tags,"highway");
                string tunnel=Get(tags,"tunnel");
                if(RoadWidths.TryGetValue(type,out float width)&&!tags.ContainsKey("area:highway")&&
                   Get(tags,"area")!="yes"&&tunnel is "" or "no" or "building_passage" or "avalanche_protector"&&
                   Get(tags,"location")!="underground"&&way.Points.Any(p=>Near(p,40)))
                {
                    float measured=Number(Get(tags,"width"),0);
                    int lanes=Mathf.Clamp(Mathf.RoundToInt(Number(Get(tags,"lanes"),0)),0,8);
                    if(lanes>0&&type is not ("footway" or "path" or "cycleway" or "steps" or "bridleway"))
                        width=lanes*Mathf.Clamp(width*.5f,2.65f,3.5f)+(type is "motorway" or "trunk"?1.05f:0);
                    width=Mathf.Clamp(measured>0?measured:width,1.0f,32);
                    string direction=Get(tags,"oneway");
                    int oneWay=direction=="-1"?-1:direction=="yes"||Get(tags,"junction")=="roundabout"||type=="motorway"?1:0;
                    city.Roads.Add(new Road{Path=way.Points,Nodes=way.Nodes,Width=width,Name=Label(tags),Type=type,OneWay=oneWay,
                        Surface=Get(tags,"surface"),Footway=Get(tags,"footway"),MeasuredWidth=measured>0,
                        Sidewalk=Get(tags,"sidewalk"),LeftWalk=Get(tags,"sidewalk:left"),RightWalk=Get(tags,"sidewalk:right"),
                        WalkSurface=Get(tags,"sidewalk:both:surface"),LeftWalkSurface=Get(tags,"sidewalk:left:surface"),
                        RightWalkSurface=Get(tags,"sidewalk:right:surface"),
                        WalkWidth=Number(Get(tags,"sidewalk:both:width"),0),LeftWalkWidth=Number(Get(tags,"sidewalk:left:width"),0),
                        RightWalkWidth=Number(Get(tags,"sidewalk:right:width"),0),Lanes=lanes,
                        LaneMarkings=Get(tags,"lane_markings")!="no",
                        Bridge=Get(tags,"bridge") is not ("" or "no"),
                        Covered=tunnel=="building_passage"||Get(tags,"covered")=="yes"});
                }
                if(tags.ContainsKey("waterway")&&way.Points.Any(p=>Near(p,50)))city.Waterways.Add(way.Points);
                if(Get(tags,"natural")=="tree_row"&&way.Points.Any(p=>Near(p,0)))city.TreeLines.Add((way.Points,tags));
                if(!outlinesInRelations.Contains(way.Id)&&Closed(way.Points)&&
                    (tags.ContainsKey("building")||tags.ContainsKey("building:part")||IsLand(tags)||ImportanceOf(tags)>0||TenantPriority(tags)>0))
                    KeepShape(way.Points,way.Id,tags,Array.Empty<Vector2[]>());
            }
            if(city.Roads.Count==0||!city.Roads.Any(road=>road.Path.Any(p=>Near(p,0))))
                throw new InvalidDataException("この範囲に走れる道路や小道がありません。中心を変えてください。");
            city.FindLandmarks();
            return city;

            bool Point(XElement element,out Vector2 point)
            {
                point=default;
                if(!double.TryParse((string)element.Attribute("lat"),NumberStyles.Float,Invariant,out double north)||
                   !double.TryParse((string)element.Attribute("lon"),NumberStyles.Float,Invariant,out double east)||
                   !double.IsFinite(north)||!double.IsFinite(east))return false;
                double difference=east-lon;
                if(difference>180)difference-=360;
                if(difference<-180)difference+=360;
                point=new Vector2((float)(difference*scale),(float)((north-lat)*MetresPerDegree));
                return true;
            }
            Way ReadWay(XElement element)
            {
                var points=new List<Vector2>();
                var ids=new List<long>();
                foreach(var nd in element.Elements("nd"))
                {
                    long node=(long?)nd.Attribute("ref")??0;
                    if(!Point(nd,out Vector2 at)&&!nodePositions.TryGetValue(node,out at))continue;
                    points.Add(at);ids.Add(node);
                }
                return new Way{Id=(long?)element.Attribute("ref")??Id(element),
                    Points=points.ToArray(),Nodes=ids.ToArray(),Tags=Tags(element)};
            }
            bool KeepShape(Vector2[] source,long id,Dictionary<string,string> tags,Vector2[][] holes)
            {
                if(source.Length<4||!source.Any(p=>Near(p,60)))return false;
                var rim=source.Take(source.Length-1).ToArray();
                float area=Mathf.Abs(Area(rim));
                if(area<3)return false;
                var shape=new Shape{Id=id,Rim=rim,Holes=holes,Tags=tags,Center=Center(rim),Area=area,
                    Importance=ImportanceOf(tags)};
                bool building=Get(tags,"building") is not ("" or "no" or "construction" or "ruins");
                if(tags.ContainsKey("building:part")&&Get(tags,"building:part")!="no")city.Parts.Add(shape);
                else if(building)city.Buildings.Add(shape);
                else if(IsLand(tags))city.Land.Add(shape);
                else if(shape.Importance>0&&Label(tags).Length>0||TenantPriority(tags)>0)
                    city.Places.Add(new Pin{Id=id,At=shape.Center,Tags=tags});
                return true;
            }
        }

        private void FindLandmarks()
        {
            foreach(var shape in Buildings)
            {
                if(shape.Id==91008673&&Japanese)
                {
                    shape.Landmark="浅草寺 本堂";
                    shape.Importance=11;
                    continue;
                }
                string name=Label(shape.Tags);
                if(name.Length>0&&shape.Importance>0)shape.Landmark=name;
            }
            foreach(var pin in Places.OrderByDescending(pin=>ImportanceOf(pin.Tags)))
            {
                int importance=ImportanceOf(pin.Tags);
                int tenant=TenantPriority(pin.Tags);
                if(importance==0&&tenant==0)continue;
                var building=Buildings.Where(shape=>Get(shape.Tags,"building")!="roof"&&
                    GroundClearance(shape.Tags)<=3.2f&&Inside(shape.Rim,pin.At)&&
                    !shape.Holes.Any(hole=>Inside(hole,pin.At))).OrderBy(shape=>shape.Area).FirstOrDefault();
                if(building!=null)
                {
                    if(tenant>Mathf.Max(TenantPriority(building.Tags),TenantPriority(building.Tenant))&&IsStreetLevel(pin.Tags))
                        building.Tenant=pin.Tags;
                    if(building.Landmark==null&&importance>=3&&pin.Name.Length>0)
                    {
                        building.Landmark=pin.Name;
                        building.Importance=importance;
                    }
                    continue;
                }
                if(importance==0||pin.Name.Length==0)continue;
                string form=Get(pin.Tags,"man_made");
                if(form==""&&Get(pin.Tags,"historic") is "monument" or "memorial")form="monument";
                if(form==""&&Get(pin.Tags,"tourism")=="artwork")form="artwork";
                if(form==""||Buildings.Any(shape=>shape.Landmark==pin.Name&&(shape.Center-pin.At).sqrMagnitude<45*45))continue;
                var shapeFromPoint=new Shape{Id=pin.Id,Center=pin.At,Tags=pin.Tags,Area=9,SiteForm=form,
                    Landmark=pin.Name,Importance=importance};
                Landmarks.Add(shapeFromPoint);
            }
            Landmarks.AddRange(Buildings.Where(shape=>shape.Landmark!=null));
            var top=Landmarks.Where(shape=>Near(shape.Center,-12))
                .OrderByDescending(shape=>shape.Importance*240+Mathf.Min(shape.Area,450)-shape.Center.sqrMagnitude*.0008f)
                .GroupBy(shape=>shape.Landmark).Select(group=>group.First()).Take(8).ToArray();
            Landmarks.Clear();
            Landmarks.AddRange(top);
        }

        private static IEnumerable<Vector2[]> Join(List<Way> members)
        {
            var queue=new List<Way>(members);
            while(queue.Count>0)
            {
                var chain=new List<Vector2>(queue[^1].Points);
                queue.RemoveAt(queue.Count-1);
                while(!Closed(chain))
                {
                    int next=queue.FindIndex(way=>Same(way.Points[0],chain[^1])||Same(way.Points[^1],chain[^1])||
                        Same(way.Points[0],chain[0])||Same(way.Points[^1],chain[0]));
                    if(next<0)break;
                    var segment=queue[next].Points;
                    queue.RemoveAt(next);
                    if(!Same(segment[0],chain[^1])&&!Same(segment[^1],chain[^1]))chain.Reverse();
                    if(Same(segment[0],chain[^1]))chain.AddRange(segment.Skip(1));
                    else chain.AddRange(segment.Reverse().Skip(1));
                }
                if(Closed(chain))yield return chain.ToArray();
            }
        }

        private static bool Same(Vector2 a,Vector2 b)=>(a-b).sqrMagnitude<.0001f;
        private static bool Closed(IReadOnlyList<Vector2> points)=>points.Count>=4&&Same(points[0],points[^1]);
        public static bool Near(Vector2 p,float margin)=>Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y))<=Radius+margin;
        private static long Id(XElement element)=>(long?)element.Attribute("id")??0;
        private static Dictionary<string,string> Tags(XElement element)
        {
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var tag in element.Elements("tag"))
            {
                string key=(string)tag.Attribute("k"),value=(string)tag.Attribute("v");
                if(key!=null&&value!=null)result[key]=value;
            }
            return result;
        }
        public static string Get(Dictionary<string,string> tags,string key)=>tags!=null&&tags.TryGetValue(key,out string value)?value:"";
        public static string Label(Dictionary<string,string> tags)
        {
            string name=Get(tags,"name:ja");
            if(name=="")name=Get(tags,"name");
            return name.Length>75?name[..75]:name;
        }
        public static float Number(string raw,float fallback)
        {
            var match=Regex.Match(raw,@"^\s*(-?[\d]+(?:\.\d+)?)\s*(m|ft|')?\s*$");
            return match.Success&&float.TryParse(match.Groups[1].Value,NumberStyles.Float,Invariant,out float value)?
                value*(match.Groups[2].Value is "ft" or "'"?.3048f:1):fallback;
        }
        public static bool IsWater(Dictionary<string,string> tags)=>Get(tags,"natural")=="water"||Get(tags,"waterway")=="riverbank";
        public static bool IsPavedArea(Dictionary<string,string> tags)=>
            Get(tags,"area:highway") is "pedestrian" or "footway" or "cycleway" or "service" or "parking" or "residential"||
            Get(tags,"area")=="yes"&&Get(tags,"highway") is "pedestrian" or "footway" or "cycleway" or "service";
        public static bool IsDistrict(Dictionary<string,string> tags)=>Get(tags,"landuse") is "commercial" or "retail" or "industrial" or "residential";
        public static bool IsSurfaceParking(Dictionary<string,string> tags)=>Get(tags,"amenity")=="parking"&&
            Get(tags,"parking") is "" or "surface" or "street_side" or "lane"&&
            Get(tags,"location") is not ("underground" or "roof");
        public static float GroundClearance(Dictionary<string,string> tags)=>Number(Get(tags,"min_height"),
            Number(Get(tags,"building:min_level"),0)*3.1f);
        private static bool IsLand(Dictionary<string,string> tags)=>IsWater(tags)||IsPavedArea(tags)||IsSurfaceParking(tags)||
            IsDistrict(tags)||Get(tags,"natural") is "wood" or "grassland" or "scrub" or "heath" or "sand" or "bare_rock" or "wetland" or "shingle" or "beach"||
            Get(tags,"landuse") is "forest" or "grass" or "meadow" or "cemetery" or "recreation_ground" or "orchard" or "vineyard" or "allotments"||
            Get(tags,"leisure") is "park" or "garden" or "pitch" or "playground" or "dog_park";
        private static int TenantPriority(Dictionary<string,string> tags)
        {
            string shop=Get(tags,"shop");
            if(shop is "no" or "vacant" or "closed")return 0;
            return shop is "mall" or "department_store"?6:shop=="supermarket"?5:shop=="convenience"?4:
                shop!=""?3:Get(tags,"amenity") is "restaurant" or "cafe" or "bar" or "fast_food" or "marketplace" or "library" or "school" or "pharmacy"?2:
                Get(tags,"office")!=""?1:0;
        }
        private static bool IsStreetLevel(Dictionary<string,string> tags)
        {
            string level=Get(tags,"level");
            if(level=="")return true;
            foreach(string value in level.Split(';'))
                if(float.TryParse(value,NumberStyles.Float,Invariant,out float floor)&&Mathf.Abs(floor)<.01f)return true;
            return false;
        }
        private static int ImportanceOf(Dictionary<string,string> tags)
        {
            string historic=Get(tags,"historic"), building=Get(tags,"building"),tourism=Get(tags,"tourism");
            if(building is "pagoda" or "gatehouse"||Get(tags,"man_made")=="tower"&&tourism=="attraction")return 10;
            if(Get(tags,"wikidata")!=""&&(historic!=""||tourism is "attraction" or "museum" or "artwork"||
                building is "church" or "temple" or "cathedral"||Get(tags,"man_made")!=""))return 8;
            if(historic is "castle" or "monument" or "city_gate"||building is "cathedral" or "temple" or "castle" or "pagoda")return 6;
            if(tourism is "museum" or "attraction"||building is "train_station" or "church" or "shrine" or "mosque"||
               Get(tags,"amenity")=="place_of_worship"&&Get(tags,"religion")=="muslim"||
               Get(tags,"man_made") is "tower" or "lighthouse" or "water_tower")return 5;
            if(historic is "memorial" or "building"||tourism is "artwork" or "viewpoint"||Get(tags,"amenity")=="place_of_worship")return 3;
            return 0;
        }
        public static float Area(IReadOnlyList<Vector2> path)
        {
            float area=0;
            for(int i=0,j=path.Count-1;i<path.Count;j=i++)area+=path[j].x*path[i].y-path[i].x*path[j].y;
            return area*.5f;
        }
        public static Vector2 Center(IReadOnlyList<Vector2> path)
        {
            Vector2 sum=Vector2.zero;
            float crossSum=0;
            for(int i=0,j=path.Count-1;i<path.Count;j=i++)
            {
                float cross=path[j].x*path[i].y-path[i].x*path[j].y;
                sum+=(path[j]+path[i])*cross;
                crossSum+=cross;
            }
            return Mathf.Abs(crossSum)>.01f?sum/(3*crossSum):path[0];
        }
        public static bool Inside(IReadOnlyList<Vector2> rim,Vector2 point)
        {
            bool inside=false;
            for(int i=0,j=rim.Count-1;i<rim.Count;j=i++)
            {
                Vector2 a=rim[i],b=rim[j];
                if((a.y>point.y)!=(b.y>point.y)&&point.x<(b.x-a.x)*(point.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }
    }
}
