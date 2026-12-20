Add-Type -AssemblyName System.Drawing
foreach($id in 'Hub','Pad'){
 $b=[Drawing.Bitmap]::new(256,256)
 $g=[Drawing.Graphics]::FromImage($b)
 $g.SmoothingMode='AntiAlias'
 $h=[Drawing.Drawing2D.GraphicsPath]::new()
 $h.AddArc(4,4,104,104,180,90);$h.AddArc(148,4,104,104,270,90);$h.AddArc(148,148,104,104,0,90);$h.AddArc(4,148,104,104,90,90);$h.CloseFigure()
 $base=if($id -eq 'Hub'){'#FFAE69','#FA5B42'}else{'#8CFFE3','#31BAAB'}
 $c=[Drawing.Drawing2D.LinearGradientBrush]::new($b.GetBounds([ref]([Drawing.GraphicsUnit]::Pixel)),[Drawing.ColorTranslator]::FromHtml($base[0]),[Drawing.ColorTranslator]::FromHtml($base[1]),65)
 $g.FillPath($c,$h)
 $ink=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#101821'))
 $p=[Drawing.Pen]::new($ink,13);$p.StartCap=$p.EndCap='Round'
 if($id -eq 'Hub'){
  $g.TranslateTransform(128,128);$g.RotateTransform(-30)
  $g.FillEllipse($ink,-68,-68,136,136)
  $g.DrawEllipse($p,-109,-28,218,56);$g.DrawArc([Drawing.Pen]::new($c,11),-109,-28,218,56,55,70)
  $g.FillEllipse([Drawing.Brushes]::White,52,-71,29,29)
 }else{
  $g.FillEllipse($ink,39,70,110,110);$g.FillEllipse($ink,107,70,110,110);$g.FillRectangle($ink,95,70,70,92)
  $g.FillEllipse($ink,36,105,74,87);$g.FillEllipse($ink,146,105,74,87)
  $q=[Drawing.Pen]::new($c,12);$q.StartCap=$q.EndCap='Round';$g.DrawLine($q,74,122,106,122);$g.DrawLine($q,90,106,90,138)
  $g.FillEllipse($c,145,121,17,17);$g.FillEllipse($c,168,101,17,17)
 }
 $ms=[IO.MemoryStream]::new();$b.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
 $o=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\ui\$id.ico"))
 $o.Write([byte[]](0,0,1,0,1,0,0,0,0,0,1,0,32,0));$o.Write([int]$ms.Length);$o.Write([int]22);$o.Write($ms.ToArray());$o.Dispose()
 $g.Dispose();$b.Dispose()
}
