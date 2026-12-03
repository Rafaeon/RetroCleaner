#Requires -Version 5.1
<#
.SYNOPSIS
    Generates the RetroCleaner application icon.

.DESCRIPTION
    Draws the icon at 256x256 (dark rounded square, orange frame and a cream
    segmented sweep) and writes a multi-resolution .ico with 16, 20, 24, 32,
    40, 48, 64, 128 and 256 px entries. A 256 px PNG preview is also saved.

    The icon is generated from code so it can be tweaked and regenerated
    without external image editors. Requires Windows PowerShell 5.1 (GDI+).

.PARAMETER OutPath
    Output .ico path. Default: src/RetroCleaner.App/Assets/retrocleaner.ico.

.PARAMETER PreviewPath
    Output 256 px PNG preview. Default: src/RetroCleaner.App/Assets/retrocleaner-256.png.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/generate-icon.ps1
#>
[CmdletBinding()]
param(
    [string]$OutPath,
    [string]$PreviewPath
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutPath) {
    $OutPath = Join-Path $repoRoot 'src\RetroCleaner.App\Assets\retrocleaner.ico'
}
if (-not $PreviewPath) {
    $PreviewPath = Join-Path $repoRoot 'src\RetroCleaner.App\Assets\retrocleaner-256.png'
}

Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class RetroCleanerIcon
{
    static readonly Color Bg = ColorTranslator.FromHtml("#151518");
    static readonly Color Accent = ColorTranslator.FromHtml("#FF5C00");
    static readonly Color Cream = ColorTranslator.FromHtml("#F4F4F2");

    static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2f;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void Bar(Graphics g, float x, float y, float w, float h, float slant)
    {
        var pts = new[]
        {
            new PointF(x, y),
            new PointF(x + w, y),
            new PointF(x + w - slant, y + h),
            new PointF(x, y + h)
        };
        using (var b = new SolidBrush(Cream))
            g.FillPolygon(b, pts);
    }

    public static Bitmap Render(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(size / 256f, size / 256f);

            using (var bg = Rounded(new RectangleF(4, 4, 248, 248), 48))
            using (var brush = new SolidBrush(Bg))
                g.FillPath(brush, bg);

            using (var frame = Rounded(new RectangleF(10, 10, 236, 236), 42))
            using (var pen = new Pen(Accent, 11f))
                g.DrawPath(pen, frame);

            Bar(g, 54, 78, 148, 28, 20);
            Bar(g, 54, 120, 114, 28, 20);
            Bar(g, 54, 162, 80, 28, 20);
        }
        return bmp;
    }

    public static Bitmap Resize(Bitmap source, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var attributes = new ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(
                    source,
                    new Rectangle(0, 0, size, size),
                    0, 0, source.Width, source.Height,
                    GraphicsUnit.Pixel,
                    attributes);
            }
        }
        return bmp;
    }

    public static void WriteIco(string path, Bitmap[] images)
    {
        var payloads = new byte[images.Length][];
        for (int i = 0; i < images.Length; i++)
            payloads[i] = images[i].Width >= 256 ? ToPng(images[i]) : ToDib(images[i]);

        using (var stream = File.Create(path))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)images.Length);

            int offset = 6 + 16 * images.Length;
            for (int i = 0; i < images.Length; i++)
            {
                int size = images[i].Width;
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write((uint)payloads[i].Length);
                writer.Write((uint)offset);
                offset += payloads[i].Length;
            }

            foreach (var payload in payloads)
                writer.Write(payload);
        }
    }

    static byte[] ToPng(Bitmap bmp)
    {
        using (var stream = new MemoryStream())
        {
            bmp.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }

    static byte[] ToDib(Bitmap bmp)
    {
        int size = bmp.Width;
        int maskStride = ((size + 31) / 32) * 4;
        int xorSize = size * size * 4;
        int andSize = maskStride * size;
        var data = new byte[40 + xorSize + andSize];

        using (var stream = new MemoryStream(data, 0, data.Length, true))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(40);
            writer.Write(size);
            writer.Write(size * 2);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(0);
            writer.Write(xorSize);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);

            var rect = new Rectangle(0, 0, size, size);
            var bits = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[size * 4];
                for (int y = size - 1; y >= 0; y--)
                {
                    Marshal.Copy(IntPtr.Add(bits.Scan0, y * bits.Stride), row, 0, row.Length);
                    writer.Write(row);
                }

                for (int y = size - 1; y >= 0; y--)
                {
                    Marshal.Copy(IntPtr.Add(bits.Scan0, y * bits.Stride), row, 0, row.Length);
                    var mask = new byte[maskStride];
                    for (int x = 0; x < size; x++)
                    {
                        if (row[x * 4 + 3] == 0)
                            mask[x >> 3] |= (byte)(0x80 >> (x & 7));
                    }
                    writer.Write(mask);
                }
            }
            finally
            {
                bmp.UnlockBits(bits);
            }
        }

        return data;
    }
}
"@

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$master = [RetroCleanerIcon]::Render(256)
$images = New-Object 'System.Drawing.Bitmap[]' $sizes.Count

try {
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $size = $sizes[$i]
        $images[$i] = if ($size -eq 256) { $master } else { [RetroCleanerIcon]::Resize($master, $size) }
    }

    $outDir = Split-Path -Parent $OutPath
    if (-not (Test-Path -LiteralPath $outDir)) {
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    }

    [RetroCleanerIcon]::WriteIco($OutPath, $images)
    $master.Save($PreviewPath, [System.Drawing.Imaging.ImageFormat]::Png)

    Write-Host ''
    Write-Host 'Icon generated' -ForegroundColor Green
    Write-Host "  ico     : $OutPath"
    Write-Host "  preview : $PreviewPath"
    Write-Host ("  sizes   : {0}" -f ($sizes -join ', '))
    Write-Host ''
}
finally {
    foreach ($image in $images) {
        if ($image) { $image.Dispose() }
    }
    $master.Dispose()
}
