# Prepares the game logos in C:\KnowledgeIsland\logo for Unity (run again after replacing a logo):
#   logo_game.png    -> Assets/KnowledgeIsland/Resources/Branding/logo_game.png  (white background made transparent, 1024 px)
#   logo_khoidong.png-> Assets/KnowledgeIsland/Resources/Branding/splash.png     (loading screen, 1600 x 900)
#   app_icon.png     -> Assets/KnowledgeIsland/Branding/app_icon.png             (white corners transparent, 1024 px)
#                       Assets/KnowledgeIsland/Branding/app_icon_background.png  (artwork inside the gold frame, adaptive icon)
# Only the white area connected to the image border is removed, so white parts inside the art stay.
#   powershell -ExecutionPolicy Bypass -File Tools\PrepareLogos.ps1
param([string]$Root = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class LogoTools
{
    // Flood fill from the border through near-white pixels; those become transparent, and the light pixels
    // touching them get partial alpha so the outline stays smooth.
    public static Bitmap RemoveBorderWhite(Bitmap source, int threshold)
    {
        int w = source.Width, h = source.Height;
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp)) g.DrawImage(source, 0, 0, w, h);
        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var px = new byte[data.Stride * h];
        Marshal.Copy(data.Scan0, px, 0, px.Length);
        int stride = data.Stride;
        var removed = new bool[w * h];
        var queue = new Queue<int>();
        Func<int, int> minC = i => Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]));
        Action<int, int> seed = (x, y) =>
        {
            int k = y * w + x;
            if (removed[k] || minC(y * stride + x * 4) < threshold) return;
            removed[k] = true; queue.Enqueue(k);
        };
        for (int x = 0; x < w; x++) { seed(x, 0); seed(x, h - 1); }
        for (int y = 0; y < h; y++) { seed(0, y); seed(w - 1, y); }
        while (queue.Count > 0)
        {
            int k = queue.Dequeue(), x = k % w, y = k / w;
            if (x > 0) seed(x - 1, y);
            if (x < w - 1) seed(x + 1, y);
            if (y > 0) seed(x, y - 1);
            if (y < h - 1) seed(x, y + 1);
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int k = y * w + x, i = y * stride + x * 4;
                if (removed[k]) { px[i + 3] = 0; continue; }
                bool edge = (x > 0 && removed[k - 1]) || (x < w - 1 && removed[k + 1]) || (y > 0 && removed[k - w]) || (y < h - 1 && removed[k + w]);
                if (!edge) continue;
                int m = minC(i);
                if (m > 170) px[i + 3] = (byte)Math.Max(60, Math.Min(255, (255 - m) * 255 / 85));
            }
        Marshal.Copy(px, 0, data.Scan0, px.Length);
        bmp.UnlockBits(data);
        return bmp;
    }

    public static Bitmap Resize(Image source, int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            using (var wrap = new ImageAttributes())
            {
                wrap.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, wrap);
            }
        }
        return bmp;
    }

    public static Bitmap Crop(Image source, Rectangle area, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(source, new Rectangle(0, 0, size, size), area, GraphicsUnit.Pixel);
        }
        return bmp;
    }
}
"@

$logo = Join-Path $Root "logo"
$res = Join-Path $Root "Assets\KnowledgeIsland\Resources\Branding"
$brand = Join-Path $Root "Assets\KnowledgeIsland\Branding"
New-Item -ItemType Directory -Force $res, $brand | Out-Null

function Save($bmp, $path) { $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); Write-Host "wrote $path" }

$src = [System.Drawing.Bitmap]::FromFile((Join-Path $logo "logo_game.png"))
$clear = [LogoTools]::RemoveBorderWhite($src, 238); $src.Dispose()
Save ([LogoTools]::Resize($clear, 1024, 1024)) (Join-Path $res "logo_game.png"); $clear.Dispose()

$src = [System.Drawing.Bitmap]::FromFile((Join-Path $logo "logo_khoidong.png"))
Save ([LogoTools]::Resize($src, 1600, 900)) (Join-Path $res "splash.png")
# tiny copy: stretched in the game it becomes a soft blur behind the picture (no readable text)
Save ([LogoTools]::Resize($src, 24, 14)) (Join-Path $res "splash_blur.png"); $src.Dispose()

$src = [System.Drawing.Bitmap]::FromFile((Join-Path $logo "app_icon.png"))
$clear = [LogoTools]::RemoveBorderWhite($src, 238)
Save ([LogoTools]::Resize($clear, 1024, 1024)) (Join-Path $brand "app_icon.png"); $clear.Dispose()
# adaptive icon background: the picture inside the gold frame (about 6 % margin on each side)
$m = [int]($src.Width * 0.075)
Save ([LogoTools]::Crop($src, (New-Object System.Drawing.Rectangle $m, $m, ($src.Width - 2 * $m), ($src.Height - 2 * $m)), 1024)) (Join-Path $brand "app_icon_background.png")
$src.Dispose()
# adaptive icon foreground: empty (the whole picture is the background layer)
$fg = New-Object System.Drawing.Bitmap 432, 432, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
Save $fg (Join-Path $brand "app_icon_foreground.png")
