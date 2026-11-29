using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed class UpgradeGlyph : MaskableGraphic
    {
        private static readonly string[][] Masks={
            new[]{"         "," X     X ","  X   X  ","   X X   ","    X    ","   XXX   ","  XXXXX  ","   XXX   ","    X    "},
            new[]{"   XXX   ","  XXXXX  ","  X   X  ","  X X X  ","  XXXXX  ","  X X X  ","  X   X  ","  XXXXX  ","         "},
            new[]{"    X    ","    X    ","X   X   X","XX  X  XX","XXXXXXXXX","XX     XX","X       X","         ","         "},
            new[]{"   X    X","  XXX  XX","   X  X X","   X X   ","   XX    ","   X     ","   X     ","   X     ","         "},
            new[]{"      X  ","     XX  ","   XXXXX ","   X XX  ","   X  X  ","   X     ","   X     ","  XX     "," XX      "},
            new[]{"     XXX ","    XXX  ","   XXX   ","  XXXXX  ","    XXX  ","   XXX   ","  XXX    ","  XX     ","  X      "},
            new[]{"X     XXX","XX   X   ","X X X    ","  X X    ","  X X    ","  X  X  X","   XXX  X","     XXXX","         "},
            new[]{"  X      "," X X   X ","  X   XX ","     XXX ","      XX ","    X  X ","  XXX  X ","XXXXX  X ","         "},
            new[]{"X   X   X","XX XXX XX","X X X X X","  X X X  ","   XXX   ","    X    ","    X    ","    X    ","         "}
        };

        private int icon=-1;

        public void Show(Mods mod,Color tint)
        {
            icon=mod switch {
                Mods.Sweep=>0,Mods.Tank=>1,Mods.Wide=>2,Mods.Fork=>3,Mods.Steer=>4,Mods.Restart=>5,
                Mods.Reclaim=>6,Mods.Amplify=>7,Mods.Spread=>8,_=>-1};
            color=tint;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if(icon<0)return;
            Rect area=GetPixelAdjustedRect();
            float step=Mathf.Min(area.width,area.height)/9;
            var tint=(Color32)color;
            var mask=Masks[icon];
            for(int row=0;row<mask.Length;row++)
            for(int column=0;column<mask[row].Length;column++)
            {
                if(mask[row][column]==' ')continue;
                float x=area.xMin+column*step,y=area.yMax-(row+1)*step;
                int start=vertices.currentVertCount;
                vertices.AddVert(new Vector3(x,y),tint,Vector2.zero);
                vertices.AddVert(new Vector3(x,y+step),tint,Vector2.zero);
                vertices.AddVert(new Vector3(x+step,y+step),tint,Vector2.zero);
                vertices.AddVert(new Vector3(x+step,y),tint,Vector2.zero);
                vertices.AddTriangle(start,start+1,start+2);
                vertices.AddTriangle(start,start+2,start+3);
            }
        }
    }
}
