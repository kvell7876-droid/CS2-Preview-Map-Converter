Add-Type -AssemblyName System.Drawing
$img=[System.Drawing.Image]::FromFile((Join-Path $PSScriptRoot 'logo.png'))
$sizes=@(16,24,32,48,64,128,256)
$out=[System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $PSScriptRoot 'logo.ico')))
try {
    $out.Write([uint16]0)
    $out.Write([uint16]1)
    $out.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    foreach($n in $sizes){
        $bmp=[System.Drawing.Bitmap]::new($img,$n,$n)
        $png=[System.IO.MemoryStream]::new()
        $bmp.Save($png,[System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        $out.Write([byte]($n%256))
        $out.Write([byte]($n%256))
        $out.Write([uint16]0)
        $out.Write([uint16]1)
        $out.Write([uint16]32)
        $out.Write([uint32]$png.Length)
        $out.Write([uint32]$offset)
        $pos=$out.BaseStream.Position
        $out.BaseStream.Position=$offset
        $out.Write($png.ToArray())
        $offset+=$png.Length
        $out.BaseStream.Position=$pos
        $png.Dispose()
    }
} finally {$out.Dispose();$img.Dispose()}
