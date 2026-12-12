$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
$layout=Get-Content 'Assets/Game/Art/Hospital/Ward1.json' -Raw -Encoding utf8 | ConvertFrom-Json
$bmp=[Drawing.Bitmap]::new(1270,1572)
$g=[Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode='AntiAlias'
$g.TextRenderingHint='AntiAliasGridFit'
function Paint([string]$color){[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($color))}
function Label([string]$txt,$x,$y,$size,$color,$align="Center"){
 $font=[Drawing.Font]::new("Malgun Gothic",$size,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
 $sf=[Drawing.StringFormat]::new()
 $sf.Alignment=$align
 $sf.LineAlignment="Center"
 $g.DrawString($txt,$font,(Paint $color),[Drawing.PointF]::new($x,$y),$sf)
 $font.Dispose()
}
function Px($x){635+$x*30}
function Pz($z){1420-$z*30}
function FillPlan($x,$z,$w,$d,$col){$g.FillRectangle((Paint $col),[single](Px ($x-$w/2)),[single](Pz ($z+$d/2)),[single]($w*30),[single]($d*30))}
$g.Clear([Drawing.ColorTranslator]::FromHtml('#F2EFE7'))
Label '명숙 종합병원   /   1층 안내도' 145 66 39 '#143239' Near
Label 'MYEONGSUK    +    01     /     32 × 42 m' 1120 68 20 '#286961' Far
FillPlan 0 21 32 42 '#d4e5dd'
foreach($a in @(@(-12,5,8,10),@(-12,20,8,20),@(12,7.5,8,15),@(12,24.25,8,11.5),@(0,12.375,9.4,6.75),@(0,25,9.4,10),@(-8.76,38.175,14.48,7.65),@(9.78,38.175,12.44,7.65))){
 FillPlan $a[0] $a[1] $a[2] $a[3] '#fffdf6'
}
foreach($b in $layout.boxes){
 $size=$b.size
 if($b.center[1] -lt 0 -or $b.center[1] -gt 2.7){continue}
 $col=if($size[1] -gt 3){'#20383b'}else{'#c2c2b9'}
 FillPlan $b.center[0] $b.center[2] $size[0] $size[2] $col
}
FillPlan -12.28 19.25 .62 .55 '#c2c2b9'
FillPlan -2.35 4.8 .78 .98 '#c2c2b9'
FillPlan 4 17.18 .78 .98 '#c2c2b9'
foreach($d in $layout.doors){
 if($d.axis -ne 'z'){FillPlan $d.x $d.z $d.width .104 '#ce713e'}else{FillPlan $d.x $d.z .104 $d.width '#ce713e'}
}
$pts=@(@(0,12.88),@(-12,2.5),@(-12,7.5),@(-12,13.5),@(-12,20.5),@(-12,27),@(12,3.65),@(12,11.4),@(12,21.45),@(12,27.3),@(0,22.4),@(0,27.5),@(-12.1,37.8),@(-4.85,37.8),@(6.8,37.8),@(13,37.8))
for($j=0;$j -lt $pts.Count;$j++){
 $x=Px $pts[$j][0]
 $y=Pz $pts[$j][1]
 $label=$layout.rooms[$j].name.Replace("   "," ")
 $width=$label.Length*20+22
 $g.FillRectangle((Paint '#fffdf6'),[float]($x-$width/2),[float]($y-20),[float]$width,40)
 Label $label $x $y 20 '#173839'
}
Label '↑  2층' 665 202 20 '#1e6256'
Label '직원 통로' 635 452 19 '#377063'
Label '외래 대기' 635 1282 20 '#377063'
Label '↑   유리 정문' 635 1462 24 '#934224'
Label '녹색   공용 동선       주황   출입구       회색   가구와 설비' 635 1520 19 '#365253'
$bmp.Save((Join-Path (Get-Location) 'Logs/Hospital/1F.png'),[Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()
