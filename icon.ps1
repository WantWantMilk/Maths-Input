Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$art=@'
<DrawingGroup xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <GeometryDrawing Geometry="M24,49 Q24,20 53,20 H175 Q204,20 204,49 V207 Q204,236 175,236 H53 Q24,236 24,207 Z">
    <GeometryDrawing.Brush><LinearGradientBrush StartPoint="0,0" EndPoint="0.65,1">
      <GradientStop Color="#41E0FF" Offset="0"/><GradientStop Color="#0985EE" Offset=".46"/><GradientStop Color="#2240C8" Offset="1"/>
    </LinearGradientBrush></GeometryDrawing.Brush>
  </GeometryDrawing>
  <GeometryDrawing Geometry="M24,105 Q38,137 95,143 Q188,154 204,199 V208 Q204,236 175,236 H53 Q24,236 24,207Z">
    <GeometryDrawing.Brush><LinearGradientBrush StartPoint=".9,0" EndPoint="0,1"><GradientStop Color="#0039A3ED" Offset="0"/><GradientStop Color="#3034BA" Offset="1"/></LinearGradientBrush></GeometryDrawing.Brush>
  </GeometryDrawing>
  <GeometryDrawing Brush="#30092CA4" Geometry="M46,122 L73,113 Q80,111 83,117 L96,146 L119,72 Q121,65 129,65 H178 Q184,65 184,71 V80 Q184,85 178,85 H137 L109,179 Q106,188 98,188 Q91,188 87,181 L67,136 L52,141 Q47,142 45,137 L42,129 Q41,124 46,122Z"/>
  <GeometryDrawing Brush="White" Geometry="M46,117 L73,108 Q80,106 83,112 L96,141 L119,67 Q121,60 129,60 H178 Q184,60 184,66 V75 Q184,80 178,80 H137 L109,174 Q106,183 98,183 Q91,183 87,176 L67,131 L52,136 Q47,137 45,132 L42,124 Q41,119 46,117Z"/>
  <GeometryDrawing Brush="#48091C6D" Geometry="M121,192 L204,109 V178 L154,226 L116,234 Q107,235 109,225Z"/>
  <GeometryDrawing Geometry="M133,183 L214,102 Q225,91 236,102 L244,110 Q255,121 244,132 L163,213 L126,226 Q118,228 120,220 Z">
    <GeometryDrawing.Brush><LinearGradientBrush StartPoint="0.36,0.36" EndPoint=".63,.63"><GradientStop Color="#FFF5AD" Offset="0"/><GradientStop Color="#FFCA42" Offset=".43"/><GradientStop Color="#FF8B15" Offset=".79"/><GradientStop Color="#EA5C11" Offset="1"/></LinearGradientBrush></GeometryDrawing.Brush>
  </GeometryDrawing>
  <GeometryDrawing Brush="#FFEBBB" Geometry="M133,183 L163,213 L126,226 Q118,228 120,220Z"/>
  <GeometryDrawing Brush="#1A2045" Geometry="M126,202 L144,220 L125,227 Q117,229 119,220Z"/>
  <GeometryDrawing Brush="#EEFAFF" Geometry="M198,118 L207,109 L237,139 L228,148Z"/>
  <GeometryDrawing Geometry="M205,111 L214,102 Q225,91 236,102 L244,110 Q255,121 244,132 L235,141 Z">
    <GeometryDrawing.Brush><LinearGradientBrush StartPoint="0,0" EndPoint="1,1"><GradientStop Color="#FFB49B" Offset="0"/><GradientStop Color="#FF5C63" Offset=".6"/><GradientStop Color="#D9265B" Offset="1"/></LinearGradientBrush></GeometryDrawing.Brush>
  </GeometryDrawing>
</DrawingGroup>
'@
$d=[Windows.Markup.XamlReader]::Parse($art)
$stream=[IO.MemoryStream]::new()
$writer=[IO.BinaryWriter]::new($stream)
$sizes=@(16,20,24,32,40,48,64,96,128,256)
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Length)
$offset=6+16*$sizes.Length
$all=@()
foreach($size in $sizes){
    $v=[Windows.Media.DrawingVisual]::new()
    $c=$v.RenderOpen()
    $c.PushTransform([Windows.Media.ScaleTransform]::new($size/256,$size/256))
    $c.DrawDrawing($d);$c.Pop();$c.Close()
    $b=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32);$b.Render($v)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
    $mem=[IO.MemoryStream]::new();$encoder.Save($mem);$bytes=$mem.ToArray()
    $writer.Write([byte]($size%256));$writer.Write([byte]($size%256));$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32);$writer.Write([int]$bytes.Length);$writer.Write([int]$offset)
    $offset+=$bytes.Length;$all+=,$bytes
    if($size -eq 256){[IO.File]::WriteAllBytes("$PSScriptRoot\MathPanel\Icon.png",$bytes)}
}
foreach($data in $all){$writer.Write([byte[]]$data)}
[IO.File]::WriteAllBytes("$PSScriptRoot\MathPanel\MathsInput.ico",$stream.ToArray())
