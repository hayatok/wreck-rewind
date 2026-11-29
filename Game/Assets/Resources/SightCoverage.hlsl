#ifndef WRECK_SIGHT_COVERAGE
#define WRECK_SIGHT_COVERAGE

float SightMatrix(float2 cell)
{
    return 2.0*abs(cell.x-cell.y)+cell.y;
}

void ClipSight(float2 pixel,float fade)
{
    if(fade<=0.0)return;
    float2 cell=floor(pixel);
    float low=SightMatrix(frac(cell*.5)*2.0);
    float high=SightMatrix(frac(floor(cell*.5)*.5)*2.0);
    float threshold=(low*4.0+high+.5)/16.0;
    clip(threshold-fade);
}

half3 SightColor(half3 surface,half fade)
{
    half brightness=dot(surface,half3(.24,.63,.13));
    return lerp(surface,brightness*half3(.79,.93,1.02),fade*.48h);
}

#endif
