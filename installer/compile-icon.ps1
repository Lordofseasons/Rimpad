# Build Windows icon resources from the original square Rimpad logo.
# Optional regeneration only. Requires FFmpeg.
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Force work | Out-Null
$sizes=@(16,20,24,28,32,36,40,44,48,64,72,80,96,128,256)
$items=@{}
foreach($n in $sizes){
 $crop=if($n -le 32){824}elseif($n -le 64){820}else{832}
 $filter="crop=$crop`:$crop,format=rgba,geq=r='r(X,Y)':g='g(X,Y)':b='b(X,Y)':a='if(gt(hypot(max(abs(X-W/2)-0.35*W,0),max(abs(Y-H/2)-0.35*H,0)),0.15*W),0,255)',scale=$n`:$n`:flags=lanczos"
 & ffmpeg -loglevel error -y -i assets\Rimpad.png -vf $filter -frames:v 1 "work\icon$n.png"
 if($LASTEXITCODE){throw 'Icon rasterization failed'}
 $items[$n]=[IO.File]::ReadAllBytes("$PWD\work\icon$n.png")
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PWD\assets\Rimpad.ico"))
try {
 $writer.Write([int16]0);$writer.Write([int16]1);$writer.Write([int16]$sizes.Count)
 $offset=6+16*$sizes.Count
 foreach($n in $sizes){
  $writer.Write([byte]($n%256));$writer.Write([byte]($n%256));$writer.Write([int16]0)
  $writer.Write([int16]1);$writer.Write([int16]32)
  $writer.Write([int]$items[$n].Length);$writer.Write([int]$offset);$offset+=$items[$n].Length
 }
 foreach($n in $sizes){$writer.Write([byte[]]$items[$n])}
}finally{$writer.Dispose()}