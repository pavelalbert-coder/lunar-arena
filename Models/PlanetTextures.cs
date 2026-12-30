// Offline generator. Run from repository root with Unity Mono and System.Drawing.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using static System.Math;

static class PlanetTextures
{
    const int Width=2048, Height=1024;
    static readonly string[] Names={"Ares","Europa","Vulcan","Titan","Viridis"};
    static readonly int[,] Base={{139,95,78},{112,141,159},{61,61,67},{164,135,96},{91,128,116}};

    static double Hash(int x,int y)
    {
        unchecked
        {
            uint a=(uint)x*1376312589u+(uint)y*789221u+7177u;
            a=(a^(a>>16))*0x7feb352du;
            a=(a^(a>>15))*0x846ca68bu;
            return (a^(a>>16))/2147483648.0-1;
        }
    }

    static double Noise(double x,double y)
    {
        int i=(int)Floor(x),j=(int)Floor(y);
        double a=x-i,b=y-j;
        a=a*a*(3-2*a);
        b=b*b*(3-2*b);
        return (1-b)*((1-a)*Hash(i,j)+a*Hash(i+1,j))
             + b*((1-a)*Hash(i,j+1)+a*Hash(i+1,j+1));
    }

    // Distances to two nearest mineral nuclei define irregular seams.
    static double Seam(double x,double y,out double face)
    {
        int i=(int)Floor(x),j=(int)Floor(y);
        double first=100,second=100;
        face=0;
        for(int v=j-2;v<=j+2;v++)
        for(int u=i-2;u<=i+2;u++)
        {
            double dx=x-u-.5-.46*Hash(u,v),dy=y-v-.5-.46*Hash(u+41,v);
            double distance=dx*dx+dy*dy;
            if(distance<first)
            {
                second=first;
                first=distance;
                face=Hash(u,v-81);
            }
            else if(distance<second) second=distance;
        }
        return Sqrt(second)-Sqrt(first);
    }

    static double Shade(int id,int x,int y)
    {
        double dust=Hash(x,y), grain=Noise(x*.38,y*.38), fine=Noise(x*.112,y*.112);
        double medium=Noise(x*.024,y*.024), broad=Noise(x*.006,y*.006);
        double u=x*.84-y*.54, v=x*.54+y*.84;
        double face,d;
        switch(id)
        {
            case 0: // Eroded wind streaks
                double w=v+15*Sin(u*.009)+28*medium*.18+27*broad;
                return 6*dust+4*grain+3*fine+6*broad+5*Noise(u/160,w/18)
                    +4*Noise(u/34,w/3)+2*Noise(u/11,w);
            case 1: // Frost and narrow, discontinuous hairline cracks
                d=Seam((x+medium*6+fine*1.6)/275,(y+8*broad+grain)/216,out face);
                return 4*dust+3*grain+4*fine+4*medium+7*broad+3*face
                    +(22+12*medium)*Exp(-d*115)-5*Exp(-d*19)+3*Noise(u/30,v/2);
            case 2: // Matte basalt, broken into broad plates
                d=Seam((u+12*medium+3*fine+grain)/184,(v+15*broad+6*medium+fine*3)/95,out face);
                return 6*dust+4*grain+3*fine+4*medium+3*broad+6*face
                    -20*Exp(-d*57)+9*Exp(-Abs(d-.046)*39);
            case 3: // Sweeping sand dunes with fine ripples
                double wave=v+26*Sin(u*.011)+12*Sin(v*.017+u*.008)+21*broad;
                double dune=Sin(wave*.054);
                return 5*dust+2*grain+2*fine+4*broad+7*dune+3*Sin(wave*.108+.7)
                    +1.8*Sin(wave*.73+medium*2);
            default: // Oxidised salt crust, shallow polygonal veins
                d=Seam((x+medium*7+grain)/138,(y+broad*13+fine*2)/121,out face);
                return 5*dust+3*grain+4*fine+5*medium+5*broad+5*face
                    +16*Exp(-d*45)+5*Exp(-d*10);
        }
    }

    static void Main()
    {
        var path="LunarArena/Assets/Resources/Planets";
        Directory.CreateDirectory(path);
        for(int id=0;id<Names.Length;id++)
        {
            byte[] pixels=new byte[Width*Height*3];
            Parallel.For(0,Height,new ParallelOptions{MaxDegreeOfParallelism=6},y=>{
                for(int x=0;x<Width;x++)
                {
                    double shade=Shade(id,x,y);
                    for(int c=0;c<3;c++)
                        pixels[3*(x+Width*y)+2-c]=(byte)Max(0,Min(255,Round(Base[id,c]+shade)));
                }
            });
            using(var bmp=new Bitmap(Width,Height,PixelFormat.Format24bppRgb))
            {
                var data=bmp.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,bmp.PixelFormat);
                Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
                bmp.UnlockBits(data);
                bmp.Save(Path.Combine(path,Names[id]+".png"),ImageFormat.Png);
            }
            Console.WriteLine(Names[id]);
        }
    }
}
