using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private const float SightCell=18f;
        private const float HoldSight=.22f;
        private const int SightCacheLimit=28;
        private static readonly int SightFadeId=Shader.PropertyToID("_SightFade");
        private static readonly int SightTintId=Shader.PropertyToID("_Tint");
        private readonly Dictionary<Vector2Int,List<SightBlocker>> sightGrid=new();
        private readonly HashSet<SightBlocker> sightCandidates=new();
        private readonly List<SightBlocker> sightFading=new();
        private readonly LinkedList<SightBlocker> sightCache=new();
        private readonly List<GameObject> overheadBuildings=new();
        private readonly List<LineRenderer> sightEdges=new();
        private MaterialPropertyBlock sightProperties;
        private Material sightLight;
        private MeshRenderer sightArrow;
        private int visibleSightEdges;

        private sealed class SightBlocker
        {
            public MeshRenderer Body;
            public Transform Transform;
            public Mesh Mesh;
            public Target Target;
            public Bounds Bounds;
            public Renderer[] Details;
            public SightGeometry Geometry;
            public LinkedListNode<SightBlocker> Cached;
            public float Fade,Requested,Hold,HeldFade;
        }

        private void BuildStreetSight(Material light)
        {
            foreach(var target in Targets)
                if(target.Building)RegisterSight(target.Model,target);
            foreach(var roof in overheadBuildings)RegisterSight(roof,null);
            overheadBuildings.Clear();
            sightProperties=new MaterialPropertyBlock();
            if(light==null||sightGrid.Count==0)return;
            sightLight=light;

            var form=new Forms();
            for(int i=0;i<2;i++)
            {
                float z=2.95f+i*.87f;
                Color tint=i==0?new Color(.97f,.72f,.25f,.83f):new Color(.92f,.61f,.21f,.63f);
                form.Quad(new Vector3(-.72f,0,z-.32f),new Vector3(0,0,z+.24f),new Vector3(0,0,z+.52f),
                    new Vector3(-.72f,0,z-.04f),tint);
                form.Quad(new Vector3(0,0,z+.24f),new Vector3(.72f,0,z-.32f),new Vector3(.72f,0,z-.04f),
                    new Vector3(0,0,z+.52f),tint);
            }
            sightArrow=Attach("Loader direction through foreground",form,Root.transform).GetComponent<MeshRenderer>();
            sightArrow.sharedMaterial=light;
            sightArrow.enabled=false;
        }

        private void RegisterSight(GameObject model,Target target)
        {
            var body=model.GetComponent<MeshRenderer>();
            var mesh=model.GetComponent<MeshFilter>()?.sharedMesh;
            if(body==null||mesh==null||mesh.vertexCount==0||body.bounds.max.y<2.65f)return;
            var blocker=new SightBlocker{Target=target,Body=body,Mesh=mesh,Transform=body.transform,Bounds=body.bounds};
            Vector2Int first=SightKey(blocker.Bounds.min),last=SightKey(blocker.Bounds.max);
            for(int x=first.x;x<=last.x;x++)
                for(int z=first.y;z<=last.y;z++)
                {
                    var cell=new Vector2Int(x,z);
                    if(!sightGrid.TryGetValue(cell,out var list))sightGrid[cell]=list=new List<SightBlocker>();
                    list.Add(blocker);
                }
        }

        private static Vector2Int SightKey(Vector3 p)=>new(Mathf.FloorToInt(p.x/SightCell),Mathf.FloorToInt(p.z/SightCell));

        public void UpdateStreetSight(Camera camera,Driving driving,float dt,bool snap)
        {
            if(sightGrid.Count==0||driving.Direction.sqrMagnitude<.01f)return;
            if(snap)ClearStreetSight();
            Vector3 car=XYZ(driving.Position);
            Vector3 heading=XYZ(driving.Direction).normalized;
            Vector3 side=Vector3.Cross(Vector3.up,heading);
            Vector3 towardCamera=-camera.transform.forward;
            float front=driving.CityGrade>1?1.1f+(driving.CityGrade-1)*.045f:1f;
            float lookAhead=Mathf.Lerp(7f,11.4f,Mathf.Clamp01(driving.Speed/34));
            Vector3 end=car+heading*lookAhead;
            float reach=Mathf.Min(camera.farClipPlane,Mathf.Max(0,camera.WorldToViewportPoint(car).z+lookAhead));
            Vector3 sweep=towardCamera*reach;
            Vector3 min=Vector3.Min(car,end)+Vector3.Min(Vector3.zero,sweep)-Vector3.one*2.8f;
            Vector3 max=Vector3.Max(car,end)+Vector3.Max(Vector3.zero,sweep)+Vector3.one*2.8f;
            var first=SightKey(min);
            var last=SightKey(max);
            sightCandidates.Clear();
            for(int x=first.x;x<=last.x;x++)
                for(int z=first.y;z<=last.y;z++)
                    if(sightGrid.TryGetValue(new Vector2Int(x,z),out var group))sightCandidates.UnionWith(group);

            Probe(car+Vector3.up*(1.58f*front),.95f);
            Probe(car+heading*(1.38f*front)+Vector3.up*.84f,.93f);
            Probe(car+side*(.91f*front)+Vector3.up*1.16f,.90f);
            Probe(car-side*(.91f*front)+Vector3.up*1.16f,.90f);

            Vector3 road=car+Vector3.up*.14f;
            float roadReach=lookAhead;
            for(float ahead=1.8f;ahead<=lookAhead;ahead+=1.25f)
                if(SolidGroundAt(road+heading*ahead))
                {
                    roadReach=ahead-.6f;
                    break;
                }
            ProbeRoad(3.25f,0,.88f);
            ProbeRoad(5.45f,.76f,.84f);
            ProbeRoad(5.45f,-.76f,.84f);
            ProbeRoad(lookAhead,0,.77f);

            float signal=0;
            visibleSightEdges=0;
            for(int i=sightFading.Count-1;i>=0;i--)
            {
                var blocker=sightFading[i];
                float target=blocker.Requested;
                blocker.Requested=0;
                if(!blocker.Body.gameObject.activeInHierarchy)
                {
                    RemoveSight(i,blocker);
                    continue;
                }
                if(target>0&&target>=blocker.HeldFade)
                {
                    blocker.Hold=HoldSight;
                    blocker.HeldFade=target;
                }
                else
                {
                    blocker.Hold=Mathf.Max(0,blocker.Hold-dt);
                    if(blocker.Hold>0)target=blocker.HeldFade;
                    else blocker.HeldFade=target;
                }
                float rate=target>blocker.Fade?17f:3.45f;
                float previous=blocker.Fade;
                blocker.Fade=snap?target:Mathf.MoveTowards(previous,target,dt*rate);
                if(blocker.Fade<=0)
                {
                    RemoveSight(i,blocker);
                    continue;
                }
                signal=Mathf.Max(signal,blocker.Fade);
                if(Mathf.Abs(blocker.Fade-previous)>.0001f)ApplySight(blocker,blocker.Fade);
                if(blocker.Fade>.22f&&blocker.Target is {Broken:false} building)
                    DrawSightFootprint(building,blocker.Fade);
            }
            HideUnusedSightEdges();
            if(sightArrow!=null)
            {
                sightArrow.enabled=signal>.27f&&roadReach>=4.25f;
                if(sightArrow.enabled)
                {
                    sightArrow.transform.SetPositionAndRotation(car+Vector3.up*.135f,
                        Quaternion.LookRotation(heading,Vector3.up));
                    sightProperties.Clear();
                    sightProperties.SetColor(SightTintId,new Color(1.42f,1.29f,1.08f,Mathf.InverseLerp(.22f,.9f,signal)*.68f));
                    sightArrow.SetPropertyBlock(sightProperties);
                }
            }

            void ProbeRoad(float ahead,float offset,float fade)
            {
                Vector3 point=road+heading*ahead+side*offset;
                if(ahead<=roadReach&&!SolidGroundAt(point))Probe(point,fade);
            }
            void Probe(Vector3 point,float fade)
            {
                Vector3 viewport=camera.WorldToViewportPoint(point);
                if(viewport.z<=camera.nearClipPlane||viewport.z>=camera.farClipPlane||
                    viewport.x is <0 or >1||viewport.y is <0 or >1)return;
                var ray=new Ray(point,towardCamera);
                float distance=viewport.z-camera.nearClipPlane;
                foreach(var blocker in sightCandidates)
                {
                    if(blocker.Requested>=fade||!blocker.Body.gameObject.activeInHierarchy)continue;
                    var bounds=blocker.Target is {Broken:true}?blocker.Body.bounds:blocker.Bounds;
                    if(!bounds.IntersectRay(ray,out float near)||near>=distance)continue;
                    var geometry=SightMesh(blocker);
                    if(!geometry.Hides(ray,distance,blocker.Transform.worldToLocalMatrix))continue;
                    if(blocker.Requested<=0&&blocker.Fade<=0)sightFading.Add(blocker);
                    blocker.Requested=fade;
                }
            }
        }

        private bool SolidGroundAt(Vector3 point)
        {
            if(!sightGrid.TryGetValue(SightKey(point),out var group))return false;
            foreach(var blocker in group)
            {
                if(blocker.Target is not {Broken:false} target||!blocker.Body.gameObject.activeInHierarchy||
                    !blocker.Bounds.Contains(new Vector3(point.x,blocker.Bounds.center.y,point.z)))continue;
                Vector2 mapPoint=new Vector2(point.x,point.z);
                if(target.Outline!=null)
                {
                    if(target.Outline.Contains(mapPoint))return true;
                    continue;
                }
                Vector2 local=Driving.Rotate(mapPoint-target.Position,-target.Angle);
                if(Mathf.Abs(local.x)<target.Half.x&&Mathf.Abs(local.y)<target.Half.y)return true;
            }
            return false;
        }

        private SightGeometry SightMesh(SightBlocker blocker)
        {
            if(blocker.Cached!=null)
            {
                sightCache.Remove(blocker.Cached);
                sightCache.AddLast(blocker.Cached);
                return blocker.Geometry;
            }
            blocker.Geometry=new SightGeometry(blocker.Mesh);
            blocker.Cached=sightCache.AddLast(blocker);
            if(sightCache.Count>SightCacheLimit)
            {
                var evicted=sightCache.First.Value;
                sightCache.RemoveFirst();
                evicted.Geometry=null;
                evicted.Cached=null;
            }
            return blocker.Geometry;
        }

        private void DrawSightFootprint(Target building,float fade)
        {
            if(sightLight==null)return;
            float strength=Mathf.InverseLerp(.22f,.93f,fade);
            if(building.Outline!=null)
            {
                DrawRing(building.Outline.Vertices,strength);
                foreach(var court in building.Outline.Holes)DrawRing(court,strength*.58f);
                return;
            }
            var edge=SightEdge(4,strength);
            for(int i=0;i<4;i++)
            {
                Vector2 local=new(i is 0 or 3?-building.Half.x:building.Half.x,i<2?-building.Half.y:building.Half.y);
                edge.SetPosition(i,XYZ(building.Position+Driving.Rotate(local,building.Angle),.12f));
            }

            void DrawRing(Vector2[] rim,float power)
            {
                int count=rim[0]==rim[^1]?rim.Length-1:rim.Length;
                var line=SightEdge(count,power);
                for(int i=0;i<count;i++)line.SetPosition(i,XYZ(rim[i],.12f));
            }
        }

        private LineRenderer SightEdge(int positions,float strength)
        {
            if(visibleSightEdges==sightEdges.Count)
            {
                var holder=new GameObject("Occluding building footprint");
                holder.transform.SetParent(Root.transform,false);
                var line=holder.AddComponent<LineRenderer>();
                line.sharedMaterial=sightLight;
                line.shadowCastingMode=ShadowCastingMode.Off;
                line.loop=true;
                line.widthMultiplier=.105f;
                line.numCornerVertices=1;
                sightEdges.Add(line);
            }
            var edge=sightEdges[visibleSightEdges++];
            edge.startColor=edge.endColor=new Color(.36f,.78f,.82f,strength*.57f);
            edge.positionCount=positions;
            edge.enabled=true;
            return edge;
        }

        private void HideUnusedSightEdges()
        {
            for(int i=visibleSightEdges;i<sightEdges.Count;i++)sightEdges[i].enabled=false;
        }

        private void ApplySight(SightBlocker blocker,float fade)
        {
            blocker.Details??=blocker.Body.GetComponentsInChildren<Renderer>(true);
            sightProperties.Clear();
            if(fade>0)sightProperties.SetFloat(SightFadeId,fade);
            foreach(var renderer in blocker.Details)renderer.SetPropertyBlock(fade>0?sightProperties:null);
        }

        private void RemoveSight(int index,SightBlocker blocker)
        {
            if(blocker.Fade>0||blocker.Details!=null)ApplySight(blocker,0);
            blocker.Fade=blocker.Requested=blocker.Hold=blocker.HeldFade=0;
            sightFading.RemoveAt(index);
        }

        public void ClearStreetSight()
        {
            for(int i=sightFading.Count-1;i>=0;i--)RemoveSight(i,sightFading[i]);
            if(sightArrow!=null)sightArrow.enabled=false;
            visibleSightEdges=0;
            HideUnusedSightEdges();
        }
    }
}
