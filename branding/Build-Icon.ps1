param([string]$OutputDirectory=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
public static class WeiMirrorIconArt {
    static GraphicsPath Rounded(float x,float y,float w,float h,float r) {
        var p=new GraphicsPath(); p.AddArc(x,y,r*2,r*2,180,90);p.AddArc(x+w-r*2,y,r*2,r*2,270,90);p.AddArc(x+w-r*2,y+h-r*2,r*2,r*2,0,90);p.AddArc(x,y+h-r*2,r*2,r*2,90,90);p.CloseFigure();return p;
    }
    public static byte[] Draw(int size) {
        using(var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb)) using(var g=Graphics.FromImage(bitmap)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.CompositingQuality=CompositingQuality.HighQuality;g.ScaleTransform(size/256f,size/256f);
            using(var path=Rounded(8,8,240,240,58)) {
                using(var fill=new LinearGradientBrush(new Point(12,12),new Point(235,240),Color.FromArgb(39,37,67),Color.FromArgb(17,19,36)))g.FillPath(fill,path);
                using(var pen=new Pen(Color.FromArgb(80,165,160,209),1.4f))g.DrawPath(pen,path);
            }
            using(var glowPath=new GraphicsPath()) {glowPath.AddEllipse(17,-3,210,200);using(var glow=new PathGradientBrush(glowPath)){glow.CenterColor=Color.FromArgb(98,152,129,234);glow.SurroundColors=new[]{Color.FromArgb(0,152,129,234)};g.FillPath(glow,glowPath);}}
            var points=new[]{new PointF(56,83),new PointF(86,181),new PointF(128,112),new PointF(170,181),new PointF(200,83)};
            using(var shadow=new Pen(Color.FromArgb(34,156,153,250),29)){shadow.StartCap=shadow.EndCap=LineCap.Round;shadow.LineJoin=LineJoin.Round;g.DrawLines(shadow,points);}
            using(var gradient=new LinearGradientBrush(new Point(45,180),new Point(205,65),Color.FromArgb(147,230,241),Color.FromArgb(241,233,255)))using(var pen=new Pen(gradient,17)){pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;g.DrawLines(pen,points);}
            using(var pen=new Pen(Color.FromArgb(215,152,223,235),4)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,148,50,74,51,237,66);g.DrawArc(pen,164,63,42,29,239,62);}
            using(var fill=new SolidBrush(Color.FromArgb(187,234,245)))g.FillEllipse(fill,182,75,6,6);
            using(var output=new MemoryStream()){bitmap.Save(output,ImageFormat.Png);return output.ToArray();}
        }
    }
}
'@
$sizes=@(16,20,24,32,40,48,64,128,256)
$images=@($sizes | ForEach-Object { ,([WeiMirrorIconArt]::Draw($_)) })
$path=Join-Path $OutputDirectory 'WeiMirror.ico'
$file=[IO.File]::Create($path);$writer=[IO.BinaryWriter]::new($file)
try {
    $writer.Write([UInt16]0);$writer.Write([UInt16]1);$writer.Write([UInt16]$sizes.Count)
    $offset=6+16*$sizes.Count
    for($i=0;$i -lt $sizes.Count;$i++) {
        $size=if($sizes[$i] -eq 256){0}else{$sizes[$i]}
        $writer.Write([Byte]$size);$writer.Write([Byte]$size);$writer.Write([Byte]0);$writer.Write([Byte]0)
        $writer.Write([UInt16]1);$writer.Write([UInt16]32);$writer.Write([UInt32]$images[$i].Length);$writer.Write([UInt32]$offset)
        $offset+=$images[$i].Length
    }
    foreach($image in $images){$writer.Write([Byte[]]$image)}
} finally {$writer.Dispose();$file.Dispose()}
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'WeiMirror.png'),[WeiMirrorIconArt]::Draw(512))
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'WeiMirror.svg') -Destination (Join-Path $OutputDirectory 'ui\icon.svg') -Force
