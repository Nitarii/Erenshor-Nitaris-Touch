# Source des logos de mods : écrit un SVG (site) et un PNG 256 px (ENT.exe) par mod.
# Les tracés n'utilisent que la syntaxe commune à SVG et WPF (M, L, Q, C, Z).
# -Only better-ui : ne régénère que ces logos.
param([string[]] $Only)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$output = Join-Path (Split-Path $PSScriptRoot) 'site/assets/logos'
New-Item -ItemType Directory -Force $output | Out-Null

# Chaque calque : tracé, remplissage, contour, épaisseur.
function New-Layer($d, $fill = 'none', $stroke = 'none', $width = 0) { @{ d = $d; fill = $fill; stroke = $stroke; width = $width } }

$logos = @{
    'enhanced-chat' = @{ back = '#1B2A3A'; layers = @(
        (New-Layer 'M 50,54 L 206,54 Q 220,54 220,68 L 220,160 Q 220,174 206,174 L 116,174 L 70,214 L 74,174 L 50,174 Q 36,174 36,160 L 36,68 Q 36,54 50,54 Z' '#F0D49A')
        (New-Layer 'M 68,92 L 188,92 M 68,134 L 134,134' 'none' '#1B2A3A' 16)
        (New-Layer 'M 168,113 L 168,155' 'none' '#2F7FB0' 14)
    ) }
    'quest-item-advisor' = @{ back = '#33291A'; layers = @(
        (New-Layer 'M 76,66 L 140,66 L 178,112 L 108,214 L 38,112 Z' '#6FC6B4')
        (New-Layer 'M 38,112 L 178,112 M 76,66 L 90,112 L 108,214 L 126,112 L 140,66' 'none' '#2C6F66' 6)
        (New-Layer 'M 174,34 L 222,34 L 210,132 L 186,132 Z M 198,148 L 218,168 L 198,188 L 178,168 Z' '#FFD36B' '#33291A' 8)
    ) }
    'buff-debuff-tooltips' = @{ back = '#2A1F2E'; layers = @(
        (New-Layer 'M 128,34 L 212,64 L 212,128 Q 212,190 128,224 Q 44,190 44,128 L 44,64 Z' '#3B2E40' '#F0D49A' 10)
        (New-Layer 'M 94,70 L 124,110 L 106,110 L 106,168 L 82,168 L 82,110 L 64,110 Z' '#7BD88F')
        (New-Layer 'M 150,78 L 174,78 L 174,136 L 192,136 L 162,176 L 132,136 L 150,136 Z' '#FF8878')
    ) }
    'better-map' = @{ back = '#1D3340'; layers = @(
        (New-Layer 'M 34,74 L 92,54 L 92,206 L 34,226 Z' '#EBD49C' '#6B5226' 6)
        (New-Layer 'M 92,54 L 152,74 L 152,226 L 92,206 Z' '#C9AC6E' '#6B5226' 6)
        (New-Layer 'M 152,74 L 210,54 L 210,206 L 152,226 Z' '#EBD49C' '#6B5226' 6)
        (New-Layer 'M 52,196 L 64,184 M 76,174 L 90,166 M 104,162 L 118,164 M 132,170 L 146,174' 'none' '#A2402F' 7)
        (New-Layer 'M 176,170 C 152,138 144,122 144,100 C 144,80 158,64 176,64 C 194,64 208,80 208,100 C 208,122 200,138 176,170 Z' '#E0574A' '#1D3340' 7)
        (New-Layer 'M 164,100 C 164,93.4 169.4,88 176,88 C 182.6,88 188,93.4 188,100 C 188,106.6 182.6,112 176,112 C 169.4,112 164,106.6 164,100 Z' '#FFE7B0')
    ) }
    'better-ui' = @{ back = '#1C2433'; layers = @(
        (New-Layer 'M 42,46 L 214,46 Q 226,46 226,58 L 226,122 Q 226,134 214,134 L 42,134 Q 30,134 30,122 L 30,58 Q 30,46 42,46 Z' '#2C3A4E' '#C9A566' 6)
        (New-Layer 'M 50,66 L 206,66 L 206,94 L 50,94 Z' '#4CC864')
        (New-Layer 'M 50,104 L 168,104 L 168,116 L 50,116 Z' '#3A7BFF')
        (New-Layer 'M 40,160 L 84,160 L 84,204 L 40,204 Z M 106,160 L 150,160 L 150,204 L 106,204 Z M 172,160 L 216,160 L 216,204 L 172,204 Z' '#E9C38F' '#6B4A26' 6)
        (New-Layer 'M 70,170 L 76,170 M 136,170 L 142,170' 'none' '#FFFFFF' 8)
        (New-Layer 'M 202,170 L 208,170' 'none' '#FF5A4A' 8)
    ) }
    'better-inventory' = @{ back = '#2A2230'; layers = @(
        (New-Layer 'M 92,58 L 164,58 L 150,92 L 106,92 Z' '#A0703F' '#5A3A1C' 6)
        (New-Layer 'M 70,92 L 186,92 Q 214,150 206,196 Q 200,224 170,224 L 86,224 Q 56,224 50,196 Q 42,150 70,92 Z' '#B9844F' '#5A3A1C' 6)
        (New-Layer 'M 98,92 L 158,92' 'none' '#FFD36B' 10)
        (New-Layer 'M 96,130 L 124,130 L 124,158 L 96,158 Z M 132,130 L 160,130 L 160,158 L 132,158 Z M 96,166 L 124,166 L 124,194 L 96,194 Z M 132,166 L 160,166 L 160,194 L 132,194 Z' '#E9C38F' '#5A3A1C' 4)
        (New-Layer 'M 214,96 L 232,116' 'none' '#F0D49A' 12)
        (New-Layer 'M 170,76 C 170,61.6 181.6,50 196,50 C 210.4,50 222,61.6 222,76 C 222,90.4 210.4,102 196,102 C 181.6,102 170,90.4 170,76 Z' '#9BD4F0' '#F0D49A' 9)
    ) }
    'community-patch' = @{ back = '#2B2238'; layers = @(
        (New-Layer 'M 44.2,172.2 L 172.2,44.2 Q 211.8,44.2 211.8,83.8 L 83.8,211.8 Q 44.2,211.8 44.2,172.2 Z' '#E9C38F' '#6B4A26' 6)
        (New-Layer 'M 160.5,123.7 L 132.3,95.5 L 95.5,132.3 L 123.7,160.5 Z' '#F7E6C4' '#B58C55' 4)
        (New-Layer 'M 72,40 L 72,92 M 46,66 L 98,66' 'none' '#7BD88F' 14)
    ) }
    'quest-helper' = @{ back = '#1B2433'; layers = @(
        (New-Layer 'M 46,52 L 166,52 Q 182,52 182,68 L 182,200 Q 182,216 166,216 L 46,216 Q 30,216 30,200 L 30,68 Q 30,52 46,52 Z' '#EBD49C' '#6B5226' 6)
        (New-Layer 'M 54,170 L 150,170 M 54,194 L 124,194' 'none' '#9C7A40' 8)
        (New-Layer 'M 88,72 L 128,72 L 118,128 L 98,128 Z' '#E0A52A' '#6B5226' 5)
        (New-Layer 'M 97,146 C 97,140 102,135 108,135 C 114,135 119,140 119,146 C 119,152 114,157 108,157 C 102,157 97,152 97,146 Z' '#E0A52A' '#6B5226' 5)
        (New-Layer 'M 198,104 L 234,204 L 198,182 L 162,204 Z' '#5CC8FF' '#1B2433' 8)
    ) }
    'spell-queue' = @{ back = '#17302A'; layers = @(
        (New-Layer 'M 108,32 L 46,142 L 92,142 L 72,224 L 150,108 L 102,108 L 134,32 Z' '#FFD36B')
        (New-Layer 'M 148,82 L 184,128 L 148,174' 'none' '#A9DDB9' 18)
        (New-Layer 'M 186,82 L 222,128 L 186,174' 'none' '#5E9C7A' 18)
    ) }
    # Mod Menu: three setting sliders and a switch.
    'mod-menu' = @{ back = '#1E2620'; layers = @(
        (New-Layer 'M 46,70 L 210,70 M 46,128 L 210,128 M 46,186 L 120,186' 'none' '#5C6B5E' 14)
        (New-Layer 'M 46,70 L 150,70 M 46,128 L 92,128' 'none' '#DDB879' 14)
        (New-Layer 'M 150,50 C 161,50 170,59 170,70 C 170,81 161,90 150,90 C 139,90 130,81 130,70 C 130,59 139,50 150,50 Z M 92,108 C 103,108 112,117 112,128 C 112,139 103,148 92,148 C 81,148 72,139 72,128 C 72,117 81,108 92,108 Z' '#F3EFE4' '#1E2620' 6)
        (New-Layer 'M 160,166 L 196,166 C 207,166 216,175 216,186 C 216,197 207,206 196,206 L 160,206 C 149,206 140,197 140,186 C 140,175 149,166 160,166 Z' '#DDB879')
        (New-Layer 'M 196,172 C 204,172 210,178 210,186 C 210,194 204,200 196,200 C 188,200 182,194 182,186 C 182,178 188,172 196,172 Z' '#1E2620')
    ) }
    # Floating Text: a speech bubble above a head.
    'floating-text' = @{ back = '#16283A'; layers = @(
        (New-Layer 'M 58,34 L 198,34 Q 220,34 220,56 L 220,108 Q 220,130 198,130 L 148,130 L 128,156 L 108,130 L 58,130 Q 36,130 36,108 L 36,56 Q 36,34 58,34 Z' '#10151C' '#F3EFE4' 8)
        (New-Layer 'M 70,66 L 186,66 M 70,98 L 146,98' 'none' '#FF9A3C' 14)
        (New-Layer 'M 128,166 C 142,166 153,177 153,191 C 153,205 142,216 128,216 C 114,216 103,205 103,191 C 103,177 114,166 128,166 Z' '#F0D49A')
        (New-Layer 'M 76,244 C 80,226 98,220 128,220 C 158,220 176,226 180,244 Z' '#5FC7D8')
    ) }
}

$brush = { param($color) if ($color -eq 'none') { $null } else { [Windows.Media.BrushConverter]::new().ConvertFromString($color) } }
$frame = 'M 40,6 L 216,6 Q 250,6 250,40 L 250,216 Q 250,250 216,250 L 40,250 Q 6,250 6,216 L 6,40 Q 6,6 40,6 Z'

foreach ($id in $logos.Keys) {
    if ($Only -and $id -notin $Only) { continue }
    $layers = @((New-Layer $frame $logos[$id].back '#C9A566' 8)) + $logos[$id].layers
    $svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256">' + "`n"
    $visual = [Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    foreach ($layer in $layers) {
        $svg += "  <path d=`"$($layer.d)`" fill=`"$($layer.fill)`" stroke=`"$($layer.stroke)`" stroke-width=`"$($layer.width)`" stroke-linejoin=`"round`" stroke-linecap=`"round`"/>`n"
        $pen = $null
        if ($layer.stroke -ne 'none') {
            $pen = [Windows.Media.Pen]::new((& $brush $layer.stroke), $layer.width)
            $pen.LineJoin = 'Round'; $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'
        }
        # F1 = règle de remplissage non-zero, comme SVG par défaut.
        $context.DrawGeometry((& $brush $layer.fill), $pen, [Windows.Media.Geometry]::Parse("F1 $($layer.d)"))
    }
    $context.Close()
    Set-Content -LiteralPath (Join-Path $output "$id.svg") -Value ($svg + '</svg>') -Encoding utf8NoBOM

    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new(256, 256, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create((Join-Path $output "$id.png"))
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
