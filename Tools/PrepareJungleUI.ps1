# Copies the Jungle GUI images the game uses into Assets/KnowledgeIsland/Resources/JungleUI
# and derives a few variants (blank leaf header without English text, recoloured buttons/bars).
#   powershell -ExecutionPolicy Bypass -File Tools\PrepareJungleUI.ps1 -Source <extracted zip>\PNG
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$Target = ""
)
$ErrorActionPreference = "Stop"
if (-not $Target) { $Target = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) "..\Assets\KnowledgeIsland\Resources\JungleUI" }
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class Img {
    static int[] Read(Bitmap b) {
        var d = b.LockBits(new Rectangle(0,0,b.Width,b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new int[b.Width*b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); return px;
    }
    static Bitmap Write(int[] px, int w, int h) {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0,0,w,h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d); return b;
    }
    static void ToHsv(int r, int g, int b, out double h, out double s, out double v) {
        double R=r/255.0,G=g/255.0,B=b/255.0, max=Math.Max(R,Math.Max(G,B)), min=Math.Min(R,Math.Min(G,B)), d=max-min;
        v=max; s=max<=0?0:d/max; h=0;
        if (d>0) { if (max==R) h=((G-B)/d)%6; else if (max==G) h=(B-R)/d+2; else h=(R-G)/d+4; h*=60; if (h<0) h+=360; }
    }
    static int FromHsv(int a, double h, double s, double v) {
        double c=v*s, x=c*(1-Math.Abs((h/60)%2-1)), m=v-c, r=0,g=0,b=0;
        if (h<60){r=c;g=x;} else if (h<120){r=x;g=c;} else if (h<180){g=c;b=x;} else if (h<240){g=x;b=c;} else if (h<300){r=x;b=c;} else {r=c;b=x;}
        return (a<<24) | ((int)Math.Round((r+m)*255)<<16) | ((int)Math.Round((g+m)*255)<<8) | (int)Math.Round((b+m)*255);
    }
    // Rotates the hue of every pixel; satScale/valScale tweak the result.
    public static Bitmap Hue(Bitmap src, double shift, double satScale, double valScale) {
        var px = Read(src);
        for (int i=0;i<px.Length;i++) {
            int a=(px[i]>>24)&255, r=(px[i]>>16)&255, g=(px[i]>>8)&255, b=px[i]&255;
            double h,s,v; ToHsv(r,g,b,out h,out s,out v);
            h=(h+shift+360)%360; s=Math.Min(1,s*satScale); v=Math.Min(1,v*valScale);
            px[i]=FromHsv(a,h,s,v);
        }
        return Write(px, src.Width, src.Height);
    }
    public static Bitmap Gray(Bitmap src, double brightness) {
        var px = Read(src);
        for (int i=0;i<px.Length;i++) {
            int a=(px[i]>>24)&255, r=(px[i]>>16)&255, g=(px[i]>>8)&255, b=px[i]&255;
            int l=(int)Math.Min(255,(r*.3+g*.59+b*.11)*brightness);
            px[i]=(a<<24)|(l<<16)|(l<<8)|l;
        }
        return Write(px, src.Width, src.Height);
    }
    // Removes the white lettering (and its dark drop shadow) from a leaf banner by diffusion in-painting
    // from the surrounding leaf pixels, so a Vietnamese title can be drawn on it at runtime.
    public static Bitmap BlankLeaf(Bitmap src, int x0, int y0, int x1, int y1) {
        int w=src.Width, h=src.Height; var px = Read(src);
        var mask = new bool[w*h];
        for (int y=y0;y<y1;y++) for (int x=x0;x<x1;x++) {
            int c=px[y*w+x], a=(c>>24)&255, r=(c>>16)&255, g=(c>>8)&255, b=c&255;
            if (a>160 && Math.Min(r,Math.Min(g,b))>150) mask[y*w+x]=true;
        }
        // grow around the letters; inside the grown area also take the dark shadow pixels
        var grown = Dilate(mask, w, h, 16);
        for (int i=0;i<px.Length;i++) {
            if (!grown[i] || mask[i]) continue;
            int c=px[i], r=(c>>16)&255, g=(c>>8)&255, b=c&255;
            if ((r*.3+g*.59+b*.11) < 75) mask[i]=true;
        }
        mask = Dilate(mask, w, h, 3);
        var rr=new double[w*h]; var gg=new double[w*h]; var bb=new double[w*h]; var known=new bool[w*h];
        for (int i=0;i<px.Length;i++) { int c=px[i]; rr[i]=(c>>16)&255; gg[i]=(c>>8)&255; bb[i]=c&255; known[i]=!mask[i] && ((c>>24)&255)>200; }
        for (int pass=0; pass<400; pass++) {
            bool any=false; var nk=(bool[])known.Clone();
            for (int y=1;y<h-1;y++) for (int x=1;x<w-1;x++) {
                int i=y*w+x; if (!mask[i] || known[i]) continue;
                double sr=0,sg=0,sb=0; int n=0;
                for (int dy=-1;dy<=1;dy++) for (int dx=-1;dx<=1;dx++) { int j=i+dy*w+dx; if (known[j]) { sr+=rr[j]; sg+=gg[j]; sb+=bb[j]; n++; } }
                if (n>=2) { rr[i]=sr/n; gg[i]=sg/n; bb[i]=sb/n; nk[i]=true; any=true; }
            }
            known=nk; if (!any) break;
        }
        // light smoothing of the filled area
        for (int it=0; it<6; it++) for (int y=1;y<h-1;y++) for (int x=1;x<w-1;x++) {
            int i=y*w+x; if (!mask[i]) continue;
            rr[i]=(rr[i]*4+rr[i-1]+rr[i+1]+rr[i-w]+rr[i+w])/8; gg[i]=(gg[i]*4+gg[i-1]+gg[i+1]+gg[i-w]+gg[i+w])/8; bb[i]=(bb[i]*4+bb[i-1]+bb[i+1]+bb[i-w]+bb[i+w])/8;
        }
        for (int i=0;i<px.Length;i++) if (mask[i] && known[i]) px[i]=(255<<24)|((int)rr[i]<<16)|((int)gg[i]<<8)|(int)bb[i];
        return Write(px, w, h);
    }
    static bool[] Dilate(bool[] m, int w, int h, int r) {
        var o=new bool[m.Length];
        for (int y=0;y<h;y++) for (int x=0;x<w;x++) {
            if (!m[y*w+x]) continue;
            for (int dy=-r;dy<=r;dy++) for (int dx=-r;dx<=r;dx++) {
                int nx=x+dx, ny=y+dy; if (nx<0||ny<0||nx>=w||ny>=h||dx*dx+dy*dy>r*r) continue; o[ny*w+nx]=true;
            }
        }
        return o;
    }
    public static Bitmap Crop(Bitmap src, int x, int y, int w, int h) { return src.Clone(new Rectangle(x,y,w,h), PixelFormat.Format32bppArgb); }
}
"@

New-Item -ItemType Directory -Force $Target | Out-Null
function Copy-Ui($from, $name) { Copy-Item (Join-Path $Source $from) (Join-Path $Target "$name.png") -Force }
function Save-Ui($bitmap, $name) { $bitmap.Save((Join-Path $Target "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png); $bitmap.Dispose() }
function Load-Ui($from) { New-Object System.Drawing.Bitmap (Join-Path $Source $from) }

# Backgrounds and panels
Copy-Ui "menu\bg.png" "bg_jungle"
Copy-Ui "pause\bg.png" "panel_wood"
Copy-Ui "level_select\bg.png" "panel_wood_tall"
Copy-Ui "pause\table.png" "paper"
Copy-Ui "level_select\table2.png" "paper_square"
Copy-Ui "level_select\table.png" "tile"
Copy-Ui "level_select\lock.png" "lock"
Copy-Ui "clouds\4.png" "bubble"
Copy-Ui "clouds\2.png" "bubble_think"
# Buttons (icons)
foreach ($b in "pause","play","restart","menu","faq","about","settings","close","ok","next","prew","prize","leader","sound","sound_off","misic","music_off","upgrade") { Copy-Ui "btn\$b.png" "icon_$b" }
Copy-Ui "menu\play.png" "big_play"
Copy-Ui "shop\btn.png" "btn_green"
Copy-Ui "upgrade\btn.png" "btn_red"
# HUD pieces
Copy-Ui "upgrade\heart.png" "heart"
Copy-Ui "upgrade\star.png" "star"
Copy-Ui "upgrade\time.png" "clock"
Copy-Ui "load_bar\bg.png" "bar_track"
Copy-Ui "load_bar\3.png" "bar_yellow"
Copy-Ui "load_bar\2.png" "bar_green"
Copy-Ui "load_bar\1.png" "bar_cyan"
Copy-Ui "match3\table_1.png" "plate_brown"
Copy-Ui "settings\95.png" "toggle_off"
Copy-Ui "settings\96.png" "toggle_on"
Copy-Ui "settings\97.png" "round_plus"
Copy-Ui "settings\98.png" "round_minus"
Copy-Ui "level_select\dot_a.png" "dot_on"
Copy-Ui "level_select\dot_d.png" "dot_off"

# Derived variants
$leaf = Load-Ui "you_win\header.png"; Save-Ui ([Img]::BlankLeaf($leaf, 110, 80, 900, 300)) "header_leaf"; $leaf.Dispose()
$btn = Load-Ui "shop\btn.png"
Save-Ui ([Img]::Hue($btn, -62, 1.0, 1.05)) "btn_orange"
Save-Ui ([Img]::Hue($btn, 100, .85, .95)) "btn_blue"
Save-Ui ([Img]::Gray($btn, 1.0)) "btn_gray"
$btn.Dispose()
$bar = Load-Ui "load_bar\2.png"; Save-Ui ([Img]::Hue($bar, -85, 1.0, 1.0)) "bar_red"; $bar.Dispose()
$star = Load-Ui "upgrade\star.png"; Save-Ui ([Img]::Gray($star, .95)) "star_gray"; $star.Dispose()
$heart = Load-Ui "upgrade\heart.png"; Save-Ui ([Img]::Gray($heart, .75)) "heart_gray"; $heart.Dispose()

$count = (Get-ChildItem $Target -Filter *.png).Count
Write-Host "JUNGLE_UI_OK $count images -> $Target"
