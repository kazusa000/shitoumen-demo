$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot "../../../../../assets/environment/lab/stage4_unity"))
Add-Type -AssemblyName System.Drawing
function Colour([string]$id,[int]$a=255){[Drawing.Color]::FromArgb($a,[Drawing.ColorTranslator]::FromHtml("#$id"))}
function Sheet([int]$w,[int]$h){
    $script:b=[Drawing.Bitmap]::new($w,$h)
    $script:g=[Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode='AntiAlias'
    $g.InterpolationMode='HighQualityBicubic'
    $g.TextRenderingHint='AntiAliasGridFit'
    $g.Clear((Colour '12232B'))
}
function Ink([string]$s,$x,$y,$px,$hex='F2F1E9',$style='Regular',$font='Microsoft YaHei UI'){
    $ft=[Drawing.Font]::new($font,$px,[Drawing.FontStyle]$style,[Drawing.GraphicsUnit]::Pixel)
    $br=[Drawing.SolidBrush]::new((Colour $hex))
    $g.DrawString($s,$ft,$br,[float]$x,[float]$y)
    $br.Dispose();$ft.Dispose()
}
function Rule($x,$y,$w,$h,$hex){
    $br=[Drawing.SolidBrush]::new((Colour $hex))
    $g.FillRectangle($br,[float]$x,[float]$y,[float]$w,[float]$h)
    $br.Dispose()
}
function Publish($name){
    $g.Dispose()
    $b.Save("$root/renders/$name.png",[Drawing.Imaging.ImageFormat]::Png)
    $b.Dispose()
}
Sheet 3000 810
$dirs='summer_afternoon','dusk_twilight','midnight_experiment'
$labels='盛夏午后','黄昏逢魔','深夜实验'
$time='SUMMER AFTERNOON','DUSK TWILIGHT','MIDNIGHT EXPERIMENT'
$acc='FFD28B','FA9070','8FC4FF'
Ink '06' 42 21 55 '72D9C7' 'Bold' 'Segoe UI'
Rule 147 36 3 55 '72D9C7'
Ink '同机位光照对照' 178 31 39 'F2F1E9' 'Bold'
Ink 'FUTURE GADGET LAB    /    LIGHTING STUDY' 510 47 25 'A9BFCA' 'Bold' 'Segoe UI'
Ink '01   LOUNGE     •     16.5 mm     /     0.72 m     /     16 : 9' 2290 41 27 'DCE8EB' 'Regular' 'Segoe UI'
for($i=0;$i -lt 3;$i++) {
    $x=44+976*$i
    $im=[Drawing.Image]::FromFile("$root/renders/$($dirs[$i])/01_lounge.png")
    $g.DrawImage($im,$x,126,960,540)
    $im.Dispose()
    Rule $x 666 960 5 $acc[$i]
    Ink $labels[$i] $x 706 37 'F2F1E9' 'Bold'
    Ink $time[$i] ($x+188) 721 24 $acc[$i] 'Bold' 'Segoe UI'
}
Publish '06_three_times_comparison'
$map=Get-Content "$root/navigation.json" -Raw -Encoding UTF8|ConvertFrom-Json
$walk=Import-Csv "$root/traversal.csv"
Sheet 1920 1080
$im=[Drawing.Image]::FromFile("$root/_tmp/nav_top.png")
$g.DrawImage($im,[Drawing.Rectangle]::new(610,0,700,1080),[Drawing.Rectangle]::new(610,0,700,1080),[Drawing.GraphicsUnit]::Pixel)
$im.Dispose()
$unit=1080/8.4
function PixelPoint($p){ [Drawing.PointF]::new([float](960+$unit*$p.x),[float](540-$unit*$p.z)) }
$nav=[Drawing.Drawing2D.GraphicsPath]::new([Drawing.Drawing2D.FillMode]::Winding)
$points=@($map.vertices|ForEach-Object {PixelPoint $_})
for($i=0;$i -lt $map.indices.Count;$i+=3){
    $nav.AddPolygon([Drawing.PointF[]]@($points[$map.indices[$i]],$points[$map.indices[$i+1]],$points[$map.indices[$i+2]]))
}
$navBrush=[Drawing.SolidBrush]::new((Colour '22E0C0' 153))
$g.FillPath($navBrush,$nav)
$navBrush.Dispose();$nav.Dispose()
$pen=[Drawing.Pen]::new((Colour 'FFC56A' 238),2.6)
$pen2=[Drawing.Pen]::new((Colour 'FFEDD0' 225),1.6)
$pen2.DashStyle='Dash'
$shade=[Drawing.SolidBrush]::new((Colour '172432' 70))
foreach($box in $map.boxes){
    if($box.id -eq 'Floor'){continue}
    $left=PixelPoint $box.min
    $right=PixelPoint $box.max
    $rect=[Drawing.RectangleF]::FromLTRB($left.X,$right.Y,$right.X,$left.Y)
    if($box.min.y -lt .1) {
        $g.FillRectangle($shade,$rect)
        $g.DrawRectangle($pen,$rect.X,$rect.Y,$rect.Width,$rect.Height)
    }else{
        $g.DrawRectangle($pen2,$rect.X,$rect.Y,$rect.Width,$rect.Height)
    }
}
$line=[Drawing.Pen]::new((Colour 'FFFFFF'),5)
$dark=[Drawing.Pen]::new((Colour '103043'),9)
$path=[Drawing.PointF[]]@($map.route|ForEach-Object {PixelPoint $_})
$g.DrawLines($dark,$path); $g.DrawLines($line,$path)
$dot=[Drawing.SolidBrush]::new((Colour '103043'))
for($i=0;$i -lt $path.Length;$i++){
    $x=$path[$i].X;$y=$path[$i].Y
    $g.FillEllipse($dot,($x-18),($y-18),36,36)
    $g.DrawEllipse($line,($x-18),($y-18),36,36)
    Ink ($i+1) ($x-10) ($y-16) 22 'F4F4ED' 'Bold' 'Segoe UI'
}
foreach($item in $pen,$pen2,$line,$dark,$dot,$shade){$item.Dispose()}
Ink '07' 50 42 57 '72D9C7' 'Bold' 'Segoe UI'
Rule 147 58 3 55 '72D9C7'
Ink '导航与碰撞' 177 53 43 'F2F1E9' 'Bold'
Ink 'FUTURE GADGET LAB    /    TRAVERSAL' 54 133 21 'A9BFCA' 'Bold' 'Segoe UI'
Rule 60 207 470 2 '39505C'
Ink '平面核验' 52 241 30 'F2F1E9' 'Bold'
Ink '4.50 × 7.50 m    •    +Z 朝北 ↑' 53 299 25 'A9BFCA'
Rule 60 380 36 24 '22D4B5'
Ink "可走区    $($map.navTriangles) 个三角面" 115 371 25
Rule 60 449 36 4 'FFC56A'
Ink '落地碰撞体' 115 429 25
Rule 60 508 14 3 'FFEDD0'
Rule 82 508 14 3 'FFEDD0'
Ink '离地碰撞体' 115 487 25
Rule 60 564 36 5 'FFFFFF'
Ink '验收路径与停靠点' 115 545 25
Rule 60 647 470 2 '39505C'
Ink '简化碰撞' 52 687 30 'F2F1E9' 'Bold'
Ink "$($map.boxes.Length) 个 BoxCollider，含地板" 53 749 25 'DCE8EB'
Ink '俯视投影不显示地板外框。' 53 803 22 'A9BFCA'
Ink '高处箱体与下方家具可能重叠。' 53 844 22 'A9BFCA'
Rule 60 971 $unit 4 'F2F1E9'
Rule 60 961 3 23 'F2F1E9'
Rule (60+$unit) 961 3 23 'F2F1E9'
Ink '1 m' (76+$unit) 950 25 'F2F1E9' 'Bold' 'Segoe UI'
Ink '行走路线' 1374 57 37 'F2F1E9' 'Bold'
Ink ('{0:F3} m    /    5 SEGMENTS' -f $map.distance[0]) 1376 123 23 '72D9C7' 'Bold' 'Segoe UI'
$labels='玄关门内','沙发南侧','茶几旁主通道','窗边电脑工位','双开隔帘','开发室实验台前'
for($i=0;$i -lt 6;$i++){
    $y=198+$i*59
    Ink ('0'+($i+1)) 1377 $y 24 '72D9C7' 'Bold' 'Segoe UI'
    Ink $labels[$i] 1443 ($y-4) 26 'F2F1E9'
}
Rule 1382 580 468 2 '39505C'
Ink '动态通行验证' 1374 615 30 'F2F1E9' 'Bold'
for($i=0;$i -lt 2;$i++){
    $y=692+$i*125
    Ink "H  $($walk[$i].height_m) m     R  $($walk[$i].radius_m) m" 1376 $y 26 'DCE8EB' 'Bold' 'Segoe UI'
    Ink $walk[$i].result 1760 $y 25 '72D9C7' 'Bold' 'Segoe UI'
    Ink "$($map.checks[$i]) 次胶囊检查   /   行走 $($walk[$i].travel_m) m" 1377 ($y+46) 22 'A9BFCA'
}
Ink 'UNITY 6.7    /    URP    /    NAVMESH' 1377 969 20 '72D9C7' 'Bold' 'Segoe UI'
Publish '07_navmesh_colliders_check'
