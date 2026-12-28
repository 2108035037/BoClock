param([switch]$SourcesOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if (-not ('BoClockQRCheck' -as [type])) {
$references = @('System.Drawing.dll')
if ($PSVersionTable.PSEdition -eq 'Core') {
    # PowerShell 7 splits Drawing across assemblies. Recent .NET versions
    # also define Bitmap interfaces in separate Windows assemblies.
    $references = @('System.Drawing.Common.dll','System.Drawing.Primitives.dll',
                    'System.Collections.dll','System.Console.dll')
    $references += @(Get-ChildItem -LiteralPath $PSHOME -Filter 'System.Private.Windows.*.dll' |
                     Select-Object -ExpandProperty FullName)
}
Add-Type -ReferencedAssemblies $references -TypeDefinition @'
using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;

// Offline optical regression check. No URL handling, data decoding or clipboard.
public static class BoClockQRCheck
{
    static int Light(Bitmap b, double x, double y)
    {
        var p = b.GetPixel((int)Math.Floor(x), (int)Math.Floor(y));
        return p.A < 240 ? -1 : (p.R * 299 + p.G * 587 + p.B * 114) / 1000;
    }
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }
    static int Edge(Bitmap b, double guess, double across, double cell, bool horizontal, int dir)
    {
        // Take the median first dark pixel in the appropriate outer finder border.
        var hits = new List<int>();
        for (int i=-2; i<=2; i++)
        {
            double other = across + i*cell;
            int start = (int)Math.Floor(guess - dir*cell*2.75);
            for (int j=0; j<cell*5.5; j++)
            {
                int v = start + j*dir;
                int value = horizontal ? Light(b,v,other) : Light(b,other,v);
                if (value >= 0 && value < 125)
                {
                    hits.Add(dir > 0 ? v : v+1);
                    break;
                }
            }
        }
        Require(hits.Count >= 3, "Finder edges missing");
        hits.Sort();
        return hits[hits.Count/2];
    }
    static void Test(string folder, string source, int n, int sx, int sy, int side, int cropX, int cropY, int cropW,
                     int screenX, Bitmap screen, double scale, string target)
    {
        using (var original = new Bitmap(Path.Combine(folder, source + ".png")))
        {
            bool large=target.StartsWith("Enlarged"); double k=(large?304:197)*scale/cropW, gX=(large?101:screenX)*scale+(sx-cropX)*k, gY=(large?68:108)*scale+(sy-cropY)*k;
            double step=k*side/n;
            int l=Edge(screen,gX,gY+3.5*step,step,true,1);
            int r=Edge(screen,gX+n*step,gY+3.5*step,step,true,-1);
            int t=Edge(screen,gY,gX+3.5*step,step,false,1);
            int b=Edge(screen,gY+n*step,gX+3.5*step,step,false,-1);
            double cellX=(r-l)/(double)n, cellY=(b-t)/(double)n;
            Require(Math.Min(cellX,cellY) >= 3 && Math.Abs(cellX/cellY-1)<.02,"Distorted QR geometry");
            int used=0, bad=0, quiet=0, whiteFail=0;
            for (int row=0;row<n;row++)
            for (int col=0;col<n;col++)
            {
                // Exclude non-binary artwork in the supplied central avatars.
                // An ordinary black/white module has a uniform interior.
                int low=255, high=0;
                for (int j=-1;j<=1;j++)
                for (int i=-1;i<=1;i++)
                {
                    int src=Light(original,sx+(col+.5+i*.25)*side/n,sy+(row+.5+j*.25)*side/n);
                    low=Math.Min(low,src);
                    high=Math.Max(high,src);
                }
                if (low < 205 && high > 50) continue;
                int sample=Light(screen,l+(col+.5)*cellX,t+(row+.5)*cellY);
                used++;
                if ((high<=50 && (sample<0 || sample>80)) || (low>=205 && sample<175)) bad++;
            }
            // Check white margins out to the fourth quiet-zone module on all sides.
            for(int i=0;i<n*2;i++)
            for(int j=0;j<4;j++)
            {
                double x=l+(.25+i*.5)*cellX,y=t+(.25+i*.5)*cellY;
                double dx=cellX*(j+.5),dy=cellY*(j+.5);
                foreach(int sample in new int[] { Light(screen,l-dx,y), Light(screen,r+dx,y), Light(screen,x,t-dy), Light(screen,x,b+dy) })
                {
                    quiet++;
                    if(sample<212) whiteFail++;
                }
            }
            Console.WriteLine("{0} {1} grid={2}x{2}, pitch={3:F2}, stable={4}, mismatch={5}, quiet={6}, marginFail={7}",
                target,source,n,Math.Min(cellX,cellY),used,bad,quiet,whiteFail);
            Require(used>=.80*n*n && bad==0 && whiteFail==0,"Optical QR regression in " + target + " " + source);
        }
    }
    public static void Verify(string root, string name, double scale)
    {
        using(var s=new Bitmap(Path.Combine(root,name+".png")))
        {
            Require(Math.Abs(s.Width-506*scale)<=1 && Math.Abs(s.Height-424*scale)<=1, "Unexpected canvas size");
            if(!name.StartsWith("Enlarged1")) Test(root,"Wechat",45,374,460,554,325,411,652,42,s,scale,name);
            if(!name.StartsWith("Enlarged0")) Test(root,"Alipay",41,246,708,767,171,633,917,267,s,scale,name);
        }
    }
    public static void SourceCheck(string root,string name,int x,int y,int width, int n)
    {
        using(var s=new Bitmap(Path.Combine(root,name+".png")))
        {
            double cell=width/(double)n;
            Require(Edge(s,x,y+3.5*cell,cell,true,1)==x && Edge(s,y,x+3.5*cell,cell,false,1)==y &&
                    Edge(s,x+width,y+3.5*cell,cell,true,-1)==x+width && Edge(s,y+width,x+3.5*cell,cell,false,-1)==y+width,
                    "Unexpected source alignment");
            Console.WriteLine("{0} source finder bounds OK",name);
        }
    }
}
'@
}
$root = $PSScriptRoot
[BoClockQRCheck]::SourceCheck($root,'Wechat',374,460,554,45)
[BoClockQRCheck]::SourceCheck($root,'Alipay',246,708,767,41)
if (-not $SourcesOnly) {
    [BoClockQRCheck]::Verify($root,'Support',1)
    [BoClockQRCheck]::Verify($root,'Support150',1.5)
}

if (-not $SourcesOnly){foreach ($n in 'Enlarged0','Enlarged1'){[BoClockQRCheck]::Verify($root,$n,1); [BoClockQRCheck]::Verify($root,($n+'-150'),1.5)}}
