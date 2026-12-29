param([string]$AssetRoot)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$modRoot  = Split-Path $PSScriptRoot -Parent
$wsRoot   = if ($AssetRoot) { (Resolve-Path -LiteralPath $AssetRoot).Path } else { Split-Path $modRoot -Parent }
$vanRoot  = Join-Path $wsRoot '原版解包素材'
$texRoot  = Join-Path $modRoot 'resources\Textures'
$paperOut = Join-Path $modRoot 'resources\Paper'
$booksOut = Join-Path $modRoot 'resources\Books'
$refPaper = Join-Path $wsRoot '鉴定品交易Mod\Textures\Paper'
$refGuideIcon = Join-Path $wsRoot '鉴定品交易Mod\Textures\Items\apt_trading_guide.png'
$draftFigs = Join-Path $modRoot '指南\插图'

New-Item -ItemType Directory -Path $paperOut -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $booksOut 'zh-cn') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $booksOut 'en-us') -Force | Out-Null

# 1. Copy Paper Book chrome assets & illustrated figures into resources/Paper
$chromeMap = @{
    'notebook_manual.png'          = 'notebook_manual.png'
    'paper_buttons_close1.png'     = 'paper_buttons_close1.png'
    'paper_buttons_screen_0.png'   = 'paper_buttons_screen_0.png'
    'paper_buttons_l_1.png'        = 'paper_buttons_l_1.png'
    'paper_buttons1.png'           = 'paper_buttons1.png'
    'apt_guide_side_tab.png'       = 'aw_guide_side_tab.png'
    'apt_guide_side_tab_active.png'= 'aw_guide_side_tab_active.png'
    'apt_guide_text_link.png'      = 'aw_guide_text_link.png'
    'apt_guide_tab_hint_arrow.png' = 'aw_guide_tab_hint_arrow.png'
}
foreach ($k in $chromeMap.Keys) {
    Copy-Item -LiteralPath (Join-Path $refPaper $k) -Destination (Join-Path $paperOut $chromeMap[$k]) -Force
}

$figMap = @{
    'quick_start_flow.png'      = 'aw_quick_start_flow.png'
    'hardcore_upgrades.png'     = 'aw_hardcore_upgrades.png'
    'original_items_coffee.png' = 'aw_original_items_coffee.png'
    'vanilla_drug_recipes.png'  = 'aw_vanilla_drug_recipes.png'
}
foreach ($k in $figMap.Keys) {
    Copy-Item -LiteralPath (Join-Path $draftFigs $k) -Destination (Join-Path $paperOut $figMap[$k]) -Force
}

# 2. Generate distinct Artisan Workshop spiral manual icon (32x48) from apt_trading_guide silhouette
$srcIcon = [System.Drawing.Bitmap]::new([string]$refGuideIcon)
$dstIcon = [System.Drawing.Bitmap]::new($srcIcon.Width, $srcIcon.Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
try {
    for ($y = 0; $y -lt $srcIcon.Height; $y++) {
        for ($x = 0; $x -lt $srcIcon.Width; $x++) {
            $c = $srcIcon.GetPixel($x, $y)
            if ($c.A -eq 0) { $dstIcon.SetPixel($x, $y, $c); continue }
            # Recolor purple cover pixels -> slate blue; crimson inner label -> warm copper
            if ($c.B -gt $c.G + 12 -and $c.R -gt $c.G + 8 -and $c.B -ge 80) {
                $nr = [Math]::Max(20, [int]($c.R * 0.56))
                $ng = [Math]::Max(30, [int]($c.G * 1.12))
                $nb = [Math]::Min(255, [int]($c.B * 0.90))
                $dstIcon.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($c.A, $nr, $ng, $nb))
            } elseif ($c.R -gt $c.G + 30 -and $c.R -gt $c.B + 20) {
                $nr = [Math]::Min(255, [int]($c.R * 1.18))
                $ng = [Math]::Min(255, [int]($c.G * 1.65))
                $nb = [Math]::Min(255, [int]($c.B * 0.95))
                $dstIcon.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($c.A, $nr, $ng, $nb))
            } else {
                $dstIcon.SetPixel($x, $y, $c)
            }
        }
    }
    $dstIcon.Save((Join-Path $texRoot 'workshop_guide.png'), [System.Drawing.Imaging.ImageFormat]::Png)
} finally {
    $srcIcon.Dispose(); $dstIcon.Dispose()
}

# 3. Render illustrated packing catalog pages
function Van($rel) { return (Join-Path $vanRoot $rel) }
function ModTex($name) { return (Join-Path $texRoot $name) }

$C_INK_BLUE = [System.Drawing.Color]::FromArgb(255, 53, 82, 113)
$C_RED      = [System.Drawing.Color]::FromArgb(255, 133, 55, 55)
$C_CREAM    = [System.Drawing.Color]::FromArgb(255, 246, 234, 214)

$fontBadgeFixed = [System.Drawing.Font]::new('Consolas', 14, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
$fontGrid   = [System.Drawing.Font]::new('Consolas', 16, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)

function Draw-Sprite($g, [string]$path, [int]$x, [int]$y, [int]$scale = 2) {
    if (!(Test-Path -LiteralPath $path)) { throw "Missing sprite: $path" }
    $src = [System.Drawing.Bitmap]::new([string]$path)
    $dw = $src.Width * $scale; $dh = $src.Height * $scale
    $oldI = $g.InterpolationMode; $oldP = $g.PixelOffsetMode
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    $sh = [System.Drawing.Bitmap]::new($src.Width, $src.Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    for ($py = 0; $py -lt $src.Height; $py++) {
        for ($px = 0; $px -lt $src.Width; $px++) {
            $c = $src.GetPixel($px, $py)
            if ($c.A -gt 12) { $sh.SetPixel($px, $py, [System.Drawing.Color]::FromArgb([Math]::Min(65, [int]($c.A * 0.25)), 40, 38, 34)) }
        }
    }
    $g.DrawImage($sh, [System.Drawing.Rectangle]::new($x + 2, $y + 3, $dw, $dh))
    $sh.Dispose()
    $g.DrawImage($src, [System.Drawing.Rectangle]::new($x, $y, $dw, $dh))
    $src.Dispose()
    $g.InterpolationMode = $oldI; $g.PixelOffsetMode = $oldP
}

function Draw-HandArrow($g, [float]$x1, [float]$y1, [float]$x2, [float]$y2, $color, [float]$width = 4.0) {
    $oldS = $g.SmoothingMode; $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $pen = [System.Drawing.Pen]::new($color, $width)
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $dx = $x2 - $x1; $dy = $y2 - $y1; $len = [Math]::Sqrt($dx*$dx + $dy*$dy)
    $ux = $dx / $len; $uy = $dy / $len; $nx = -$uy; $ny = $ux
    $bend = [Math]::Min(4.0, $len * 0.08)
    $g.DrawCurve($pen, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new($x1, $y1), [System.Drawing.PointF]::new(($x1+$x2)*0.5+$nx*$bend, ($y1+$y2)*0.5+$ny*$bend), [System.Drawing.PointF]::new($x2-$ux*2, $y2-$uy*2)), [float]0.5)
    $hl = [Math]::Min(10.5, [Math]::Max(7.0, $len * 0.25)); $hw = $hl * 0.58
    $g.DrawLines($pen, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new($x2-$ux*$hl+$nx*$hw, $y2-$uy*$hl+$ny*$hw), [System.Drawing.PointF]::new($x2, $y2), [System.Drawing.PointF]::new($x2-$ux*$hl-$nx*$hw, $y2-$uy*$hl-$ny*$hw)))
    $pen.Dispose(); $g.SmoothingMode = $oldS
}

function Draw-CornerBadge($g, [int]$rightX, [int]$bottomY, [string]$text, [bool]$isGrid) {
    $oldS = $g.SmoothingMode; $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $font = if ($isGrid) { $fontGrid } else { $fontBadgeFixed }
    $bg = if ($isGrid) { $C_RED } else { $C_INK_BLUE }
    $sz = $g.MeasureString($text, $font)
    $pw = [Math]::Ceiling($sz.Width) + 10
    $ph = [Math]::Ceiling($sz.Height) + 3
    $x = $rightX - $pw + 12
    $y = $bottomY - $ph + 6
    if ($isGrid) {
        $pw = 51; $ph = 24
        $x = $rightX - 34; $y = $bottomY - 16
    }
    $r = $ph / 2.0
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90); $path.AddArc($x+$pw-$d, $y, $d, $d, 270, 90)
    $path.AddArc($x+$pw-$d, $y+$ph-$d, $d, $d, 0, 90); $path.AddArc($x, $y+$ph-$d, $d, $d, 90, 90); $path.CloseFigure()
    $brBg = [System.Drawing.SolidBrush]::new($bg)
    $pnRim = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(220, 246, 240, 224), 1.6)
    $g.FillPath($brBg, $path); $g.DrawPath($pnRim, $path)
    $brBg.Dispose(); $pnRim.Dispose(); $path.Dispose()

    $brFg = [System.Drawing.SolidBrush]::new($C_CREAM)
    $sf = [System.Drawing.StringFormat]::new(); $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    if ($isGrid) {
        # Three rows of three filled squares, then the slot count.
        $g.SmoothingMode = 'None'
        for ($i = 0; $i -lt 3; $i++) {
            for ($j = 0; $j -lt 3; $j++) {
                $g.FillRectangle($brFg, ($x+8+$i*5), ($y+5+$j*5), 4, 4)
            }
        }
        $x += 20; $pw -= 20
    }
    $g.DrawString($text, $font, $brFg, [System.Drawing.RectangleF]::new($x, $y + 0.5, $pw, $ph), $sf)
    $brFg.Dispose(); $sf.Dispose()
    $g.SmoothingMode = $oldS
}

# One active output sprite per catalog row. The native seed packet has no mod sprite.
$catalogRecipes = @{}
foreach ($line in [IO.File]::ReadLines((Join-Path $modRoot 'resources\packaging.tsv'))) {
    if ($line.StartsWith('#') -or [string]::IsNullOrWhiteSpace($line)) { continue }
    $f = $line.Split([char]9)
    if ($f[4] -ne 'active') { continue }
    $key = if ($f[8]) { $f[8] } else { $f[9] }
    $grid = $f.Length -gt 13 -and $f[13]
    $catalogRecipes.Add($key, @{
        Id = $f[1]; Count = [int]$f[5]; Grid = $grid
        Capacity = [int]$f[6] * [int]$f[7]
        Inputs = @($f[1]) + @(if ($f.Length -gt 12 -and $f[12]) { $f[12].Split(',') })
    })
}

# The other locales replace these two book defaults through guide.text.mix_*.
$familyHints = @{
    raw_meat = @('任意生肉', 'Any raw meat')
    large_fish_fillet = @('任意鱼肉片', 'Any fish fillet')
    eel_fillet = @('任意鳗鱼肉片', 'Any eel fillet')
    nutrifruit = @('任意营养果', 'Any nutrifruit')
    fillerweed = @('任意填料草', 'Any fillerweed')
    kotton_fiber = @('任意韧棉纤维', 'Any kotton fiber')
    meal_cap = @('可食用帽菇', 'Edible caps')
    dream_cap = @('不可食用梦帽菇', 'Inedible dream caps')
    feces_medium = @('任意动物粪便', 'Any animal dung')
    blank_keycard = @('任意钥匙卡', 'Any keycard')
    mag_10mm = @('任意弹匣', 'Any magazine')
    rds = @('导轨与下挂配件', 'Rail & underbarrel')
    stock = @('枪托与枪管配件', 'Stocks & barrels')
    internal_springs = @('特殊配件', 'Special parts')
}
$groupIcons = @{
    shotgun = Van '远程武器/“壁垒”双动式霰弹枪.png'
    heavy_handmade_pistol = Van '远程武器/“铁铸10”手枪.png'
    kitchen_cleaver = Van '近战武器/切肉刀.png'
    glass_cullet = Van '基础材料/碎玻璃料.png'
    glass_shard_shiv = Van '近战武器/玻璃刀.png'
}

function E([string]$source, [string]$output, [string]$key = [IO.Path]::GetFileNameWithoutExtension($output)) {
    $recipe = $catalogRecipes[$key]
    if (!$recipe -or $recipe.Listed) { throw "Missing or duplicate catalog entry: $key" }
    $recipe.Listed = $true
    $hint = if ($familyHints.ContainsKey($recipe.Id)) { $recipe.Id }
    $icons = @($source)
    if (!$hint -and $recipe.Inputs.Count -gt 1) {
        foreach ($id in $recipe.Inputs | Select-Object -Skip 1) {
            if (!$groupIcons[$id]) { throw "Missing grouped input icon: $id" }
            $icons += $groupIcons[$id]
        }
        # Put the taller icon above the baton.
    }
    if ($recipe.Grid -and !$hint -and $icons.Count -eq 1) { throw "Missing mixed recipe layout: $key" }
    return @{ Icons = $icons; Out = $output; Hint = $hint; Recipe = $recipe }
}

function Draw-InputBrace($g, [int]$cy, [int]$half) {
    $top = $cy - $half; $bottom = $cy + $half
    $pen = [System.Drawing.Pen]::new($C_INK_BLUE, 3.3)
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $old = $g.SmoothingMode
    try {
        $g.SmoothingMode = 'AntiAlias'
        $path.AddBezier(150, $top, 174, ($top+1), 149, ($cy-6), 177, $cy)
        $path.AddBezier(177, $cy, 150, ($cy+7), 174, ($bottom-1), 150, $bottom)
        $g.DrawPath($pen, $path)
    } finally { $g.SmoothingMode = $old; $pen.Dispose(); $path.Dispose() }
}

function Get-CatalogIcon($path, $limit) {
    $im = [System.Drawing.Bitmap]::new([string]$path)
    try {
        $scale = if ($im.Width * 2 -le $limit) { 2 } else { 1 }
        return [pscustomobject]@{ Path=$path; W=$im.Width*$scale; H=$im.Height*$scale; Scale=$scale }
    } finally { $im.Dispose() }
}

function Render-CatalogImage([object[]]$entries, [string]$outFile) {
    $rows = foreach ($entry in $entries) {
        $group = $entry.Icons.Count -gt 1
        $limit = if ($group) { 104 } elseif ($entry.Hint) { 112 } else { 172 }
        $icons = @(foreach ($path in $entry.Icons) { Get-CatalogIcon $path $limit })
        $stack = ($icons | Measure-Object -Property H -Sum).Sum + 12 * ($icons.Count - 1)
        $product = Get-CatalogIcon $entry.Out 212
        $minHeight = if ($group) { $stack + 12 } elseif ($entry.Hint) { [Math]::Max(96, $stack) } else { $stack }
        [pscustomobject]@{
            Entry=$entry; Icons=$icons; Stack=$stack; Product=$product
            Height=[Math]::Max([int]$minHeight, [int]$product.H)
        }
    }
    $gapY = if ($entries.Count -le 3) { 26 } elseif ($entries.Count -eq 4) { 20 } else { 14 }
    $totalH = 16 + ($rows | Measure-Object -Property Height -Sum).Sum + ($entries.Count - 1) * $gapY
    if ($entries[-1].Recipe.Grid) { $totalH += 4 } # Leave the bottom rim of the capacity badge visible.
    $bArt = [System.Drawing.Bitmap]::new(506, $totalH, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bArt)
    $hints = @()
    try {
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $curY = 8
        foreach ($row in $rows) {
            $cy = $curY + $row.Height / 2
            $entry = $row.Entry; $recipe = $entry.Recipe
            $top = $cy - $row.Stack / 2
            $group = $row.Icons.Count -gt 1
            foreach ($icon in $row.Icons) {
                $left = if ($group -or $entry.Hint) { 100 - $icon.W / 2 } else { 166 - $icon.W }
                Draw-Sprite $g $icon.Path $left $top $icon.Scale
                if (!$recipe.Grid -and !$group) { Draw-CornerBadge $g ($left+$icon.W) ($top+$icon.H) ('x'+$recipe.Count) $false }
                $top += $icon.H + 12
            }
            if ($group) {
                Draw-InputBrace $g $cy ($row.Stack / 2 + 4)
                # One count for both choices together.
                if (!$recipe.Grid) { Draw-CornerBadge $g 222 ($cy-16) ('x'+$recipe.Count) $false }
            }
            if ($entry.Hint) {
                # The label stays selectable by locale. Store its anchor in source pixels.
                $hints += @{ Id=$entry.Hint; X=228; Y=$cy }
                Draw-HandArrow $g 173 $cy 283 $cy $C_INK_BLUE 3.8
            } else {
                Draw-HandArrow $g 194 $cy 260 $cy $C_INK_BLUE 3.8
            }
            $out = $row.Product
            $outX = if ($entry.Hint -or $group) { 305 } else { 286 }
            $outY = $cy - $out.H / 2
            Draw-Sprite $g $out.Path $outX $outY $out.Scale
            if ($recipe.Grid) { Draw-CornerBadge $g ($outX+$out.W) ($outY+$out.H) ([string]$recipe.Capacity) $true }
            $curY += $row.Height + $gapY
        }
        $bArt.Save($outFile, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $g.Dispose(); $bArt.Dispose() }
    return @{ W = 506; H = $totalH; Hints = $hints }
}

# Packing catalog, auto-paginated at five recipes per page.
$catalogCategories = @(
    @{
        Slug = 'sec_food'; Zh = '食品'; En = 'Food'; Count = 17
        Items = @(
            (E (Van '食品饮品\繁星果糊.png')           (ModTex 'galaxy_blend_pack.png')),
            (E (Van '食品饮品\合成奶酪.png')           (ModTex 'processed_cheese_pack.png')),
            (E (Van '食品饮品\“泥炭”合成肉.png')       (ModTex 'processed_meat_pack.png')),
            (E (Van '食品饮品\猫咪巧克力棒.png')       (ModTex 'cat_bar_pack.png')),
            (E (Van '食品饮品\轻食能量棒.png')         (ModTex 'li_eat_snackbar_pack.png')),
            (E (Van '食品饮品\贝氏优质香草冰淇淋.png') (ModTex 'beis_icecream_pack.png')),
            (E (Van '食品饮品\生肉（标准）.png')       (ModTex 'raw_meat_pack.png')),
            (E (Van '水产养殖\鱼肉片（大）.png')       (ModTex 'fish_fillet_pack.png')),
            (E (Van '水产养殖\鳗鱼肉片.png')       (ModTex 'eel_fillet_pack.png')),
            (E (Van '水产养殖\鱼子酱.png')             (ModTex 'caviar_pack.png')),
            (E (Van '药品\一板零嚼.png')               (ModTex 'zerochew_pack.png')),
            (E (Van '食品饮品\动物脂肪.png')           (ModTex 'fat_meat_pack.png')),
            (E (Van '食品饮品\速食拉面.png')           (ModTex 'cup_noodle_pack.png')),
            (E (Van '水产养殖\罗非鱼卵.png') (ModTex 'tilapia_roe_pack.png')),
            (E (Van '水产养殖\阴沟罗非鱼卵.png') (ModTex 'gutter_tilapia_roe_pack.png')),
            (E (Van '水产养殖\植皮罗非鱼卵.png') (ModTex 'graft_tilapia_roe_pack.png')),
            (E (Van '水产养殖\鱼类边角料.png') (ModTex 'fish_scrap_pack.png'))
        )
    },
    @{
        Slug = 'sec_drinks'; Zh = '饮品'; En = 'Drinks'; Count = 15
        Items = @(
            (E (Van '食品饮品/努特加.png') (ModTex 'nudka_pack.png')),
            (E (Van '食品饮品\代糖果汁.png') (ModTex 'processed_juice_pack.png')),
            (E (Van '食品饮品\碳酸代乳.png') (ModTex 'processed_milk_pack.png')),
            (E (Van '食品饮品\汽水.png')     (ModTex 'soda_red_pack.png')),
            (E (Van '食品饮品\能量饮料.png') (ModTex 'energy_drink_pack.png')),
            (E (Van '酿酒用品/合成/荧光莓果酿（1档）.png') (ModTex 'wine_1_pack.png')),
            (E (Van '酿酒用品/合成/荧光莓果酿（2档）.png') (ModTex 'wine_2_pack.png')),
            (E (Van '酿酒用品/合成/阴光莓果酿.png') (ModTex 'wine_counterfeit_pack.png')),
            (E (Van '酿酒用品/合成/荧光莓果酿（3档）.png') (ModTex 'wine_3_pack.png')),
            (E (Van '酿酒用品/合成/荧光莓果酿（4档）.png') (ModTex 'wine_4_pack.png')),
            (E (Van '酿酒用品/合成/荧光莓果酿（5档）.png') (ModTex 'wine_5_pack.png')),
            (E (Van '酿酒用品/酒瓶.png') (ModTex 'wine_empty_pack.png')),
            (E (Van '食品饮品/空啤酒瓶.png') (ModTex 'empty_beer_bottle_pack.png')),
            (E (Van '酿酒用品/合成/荧光莓果酿（0档）.png') (ModTex 'wine_0_pack.png')),
            (E (Van '食品饮品/红魔鬼啤酒.png') (Van '食品饮品/beer_case/红魔鬼啤酒箱（切片8）.png') 'beerCase')
        )
    },
    @{
        Slug = 'sec_produce'; Zh = '农产品'; En = 'Produce'; Count = 8
        Items = @(
            (E (Van '种植用品\营养果（加大）.png') (ModTex 'nutrifruit_pack.png')),
            (E (Van '种植用品\填料草.png') (ModTex 'fillerweed_pack.png')),
            (E (Van '种植用品\韧棉纤维（大）.png') (ModTex 'kotton_fiber_pack.png')),
            (E (Van '种植用品\水培芦苇滤芯.png')   (ModTex 'hydroreed_filter_pack.png')),
            (E (Van '种植用品\食用帽菇（大）.png')   (ModTex 'meal_cap_pack.png')),
            (E (Van '种植用品\梦帽菇（大）.png')   (ModTex 'dream_cap_pack.png')),
            (E (Van '种植用品\梦魇帽菇.png')       (ModTex 'nightmare_cap_pack.png')),
            (E (Van '酿酒用品\荧光莓.png') (ModTex 'wine_berry_pack.png'))
        )
    },
    @{
        Slug = 'sec_farming'; Zh = '种植与发酵原料'; En = 'Farming & Brewing'; Count = 12
        Items = @(
            (E (Van '种植用品\咖啡豆.png')       (ModTex 'coffee_bean_pack.png')),
            (E (Van '种植用品\营养果种子.png')   (Van '种植用品\一包营养果种子.png') 'nutrifruit_seed_packet'),
            (E (Van '种植用品\梦帽菇孢子.png')   (ModTex 'dream_cap_seed_pack.png')),
            (E (Van '种植用品\填料草种子.png')   (ModTex 'fillerweed_seed_pack.png')),
            (E (Van '种植用品\韧棉种子.png')     (ModTex 'kotton_seed_pack.png')),
            (E (Van '种植用品\水培芦苇种子.png') (ModTex 'hydroreed_seed_pack.png')),
            (E (Van '种植用品\荧光莓种子.png')   (ModTex 'bloomberry_seed_pack.png')),
            (E (Van '发酵原料\酵母.png')     (ModTex 'wine_yeast_pack.png')),
            (E (Van '发酵原料\超级酵母.png')     (ModTex 'wine_superyeast_pack.png')),
            (E (Van '发酵原料\合成酵母.png')     (ModTex 'wine_yeast_red_pack.png')),
            (E (Van '畜牧养殖/动物粪便.png') (ModTex 'feces_medium_pack.png')),
            (E (Van '种植用品/水培营养片.png') (ModTex 'nutrient_tablet_pack.png'))
        )
    },
    @{
        Slug = 'sec_household'; Zh = '日用品'; En = 'Household'; Count = 16
        Items = @(
            (E (Van '日用品/“永恒”焕活精华液.png') (ModTex 'skincare_cream_pack.png')),
            (E (Van '日用品/“本源”费洛蒙香水.png') (ModTex 'pheromone_perfume_pack.png')),
            (E (Van '日用品/“同步”神经活性香水.png') (ModTex 'neuroactive_perfume_pack.png')),
            (E (Van '日用品\一卷厕纸.png')             (ModTex 'toilet_paper_pack.png')),
            (E (Van '日用品\一卷纸巾.png')         (ModTex 'paper_towel_pack.png')),
            (E (Van '日用品\一盒帕克斯卫生棉条.png')         (ModTex 'box_tampon_pack.png')),
            (E (Van '日用品\一瓶四合一洗涤剂.png') (ModTex 'shampoo_pack.png')),
            (E (Van '日用品\一支牙膏.png')         (ModTex 'toothpaste_pack.png')),
            (E (Van '日用品\一包海明威香烟.png')   (ModTex 'packet_red_cigarette_pack.png')),
            (E (Van '彩票\彩票.png')             (ModTex 'lottery_ticket_pack.png')),
            (E (Van '彩票\刮刮乐彩票.png') (Van '彩票\一叠刮刮乐彩票（5张）.png') 'scratcher_stack'),
            (E (Van '近战武器\美工刀.png')         (ModTex 'box_cutter_pack.png')),
            (E (Van '杂项/一次性钥匙卡（空白）.png') (ModTex 'blank_keycard_pack.png')),
            (E (Van '日用品/一盒瑞克斯避孕套.png') (ModTex 'pack_condom_pack.png')),
            (E (Van '设备/一次性涡轮增压器.png') (ModTex 'turbo_booster_pack.png')),
            (E (Van '设备/高级涡轮增压器.png') (ModTex 'turbo_booster_adv_pack.png'))
        )
    },
    @{
        Slug = 'sec_water'; Zh = '净水用品'; En = 'Water Supplies'; Count = 6
        Items = @(
            (E (Van '净水用品/海德拉科技微型净水器.png') (ModTex 'hydra_purifier.png')),
            (E (Van '净水用品\净水药片.png')                   (ModTex 'water_tablet_pack.png')),
            (E (Van '净水用品\水质检测试纸（strip_new）.png')  (ModTex 'water_test_strip_pack.png')),
            (E (Van '净水用品\滤水器.png')                     (ModTex 'large_water_filter.png')),
            (E (Van '护甲装备\韧棉织物.png')                 (ModTex 'kotton_fabric_pack.png')),
            (E (Van '净水用品/高级滤水器.png') (ModTex 'self_cleaning_filter.png'))
        )
    },
    @{
        Slug = 'sec_medical'; Zh = '药品与医疗用品'; En = 'Medical'; Count = 24
        Items = @(
            (E (Van '设备/外科手术工具套装.png') (ModTex 'surgery_tool_pack.png')),
            (E (Van '药品\咖啡因药片.png')         (ModTex 'caffeine_pack_x8.png')),
            (E (Van '药品\避孕药.png')             (ModTex 'birth_control_pill_pack.png')),
            (E (Van '药品\山奈德片.png')           (ModTex 'zyanide_pill_pack.png')),
            (E (Van '药品\芬太片.png')         (ModTex 'fanta_pill_pack.png')),
            (E (Van '药品\噬菌霉素片.png')       (ModTex 'phagimycin_pill_pack.png')),
            (E (Van '药品\无证噬菌霉素片.png') (ModTex 'unlicensed_phagimycin_pill_pack.png')),
            (E (Van '药品\南丁格尔软膏.png')       (ModTex 'salve_pack.png')),
            (E (Van '药品\纳洛通注射器.png')  (ModTex 'pure_white_injector_pack.png')),
            (E (Van '药品\奥克莫吸注射器.png')  (ModTex 'pink_alt_injector_pack.png')),
            (E (Van '药品\奥克西莫注射器.png')         (ModTex 'pink_injector_pack.png')),
            (E (Van '药品\免疫宁注射器.png')       (ModTex 'large_purple_injector_pack.png')),
            (E (Van '药品\赛纳普斯注射器.png')     (ModTex 'black_injector_pack.png')),
            (E (Van '药品\一小瓶“梦尘”.png')       (ModTex 'dream_dust_pack.png')),
            (E (Van '药品\一小瓶“梦魇尘”.png')     (ModTex 'nightmare_dust_pack.png')),
            (E (Van '药品\基础绷带.png')           (ModTex 'bandage_item_pack.png')),
            (E (Van '药品\外用药膏绷带.png')       (ModTex 'topical_bandage_item_pack.png')),
            (E (Van '药品\止血绷带.png')           (ModTex 'hemostatic_bandage_item_pack.png')),
            (E (Van '药品\罗非鱼植皮片.png')       (ModTex 'tilapia_skin_graft_pack.png')),
            (E (Van '药品\血袋.png')               (ModTex 'blood_bag_pack.png')),
            (E (Van '药品\一袋“蓝血”.png')         (ModTex 'blue_blood_bag_pack.png')),
            (E (Van '药品\嗅盐.png')               (ModTex 'smelling_salt_pack.png')),
            (E (Van '药品\医用酒精.png') (ModTex 'large_alcohol_bottle.png')),
            (E (Van '基础材料\医疗用品（普通）.png') (ModTex 'common_medical_pack.png'))
        )
    },
    @{
        Slug = 'sec_industrial'; Zh = '工业材料'; En = 'Industrial Materials'; Count = 19
        Items = @(
            (E (Van '基础材料\电子元件（普通）.png') (ModTex 'common_electronic_pack.png')),
            (E (Van '基础材料\废金属.png')           (ModTex 'scrap_metal_pack.png')),
            (E (Van '基础材料\化学用品（普通）.png') (ModTex 'common_chemical_pack.png')),
            (E (Van '基础材料\化学用品（管制）.png') (ModTex 'restricted_chemical_pack.png')),
            (E (Van '基础材料\3D打印耗材.png')       (ModTex 'printer_plastic_pack.png')),
            (E (Van '基础材料\枪械零件.png')         (ModTex 'gun_part_pack.png')),
            (E (Van '基础材料\金属矿石.png')         (ModTex 'common_ore_pack.png')),
            (E (Van '基础材料\金属锭.png')           (ModTex 'metal_ingot_pack.png')),
            (E (Van '基础材料\金属螺丝.png')         (ModTex 'nuts_metal_pack.png')),
            (E (Van '基础材料\线缆.png')             (ModTex 'wire_pack.png')),
            (E (ModTex 'yellow_crystal_slag.png')     (ModTex 'yellow_crystal_slag_pack.png')),
            (E (Van '基础材料\垃圾.png')             (ModTex 'junk_pack.png')),
            (E (Van '设备/一次性电池（100%）.png') (ModTex 'energy_credit_dis_pack.png')),
            (E (Van '设备/自充电能量电池（100%）.png') (ModTex 'energy_credit_breeder_pack.png')),
            (E (Van '设备/能量电池（100%）.png') (ModTex 'energy_credit_pack.png')),
            (E (Van '设备/能量电池（2型）（100%）.png') (ModTex 'energy_credit_ext_pack.png')),
            (E (Van '近战武器/碎玻璃.png') (ModTex 'glass_shard_pack.png')),
            (E (Van '基础材料/电子元件（稀有）.png') (ModTex 'rare_electronic_pack.png')),
            (E (Van '基础材料/电子元件（超科技）.png') (ModTex 'hypertech_electronic_pack.png'))
        )
    },
    @{
        Slug = 'sec_weapons'; Zh = '武器与弹药'; En = 'Weapons & Ammunition'; Count = 38
        Items = @(
            (E (Van '近战武器/短柄斧.png') (ModTex 'hatchet_pack.png')),
            (E (Van '安保装备\10毫米弹药.png')       (ModTex 'heavy_pistol_ammo_pack.png')),
            (E (Van '安保装备\10毫米弹药（穿甲弹）.png') (ModTex 'heavy_pistol_ammo_p_pack.png')),
            (E (Van '安保装备\10毫米弹药（非致命）.png') (ModTex 'heavy_pistol_ammo_nl_pack.png')),
            (E (Van '安保装备\.22 SR弹药.png')        (ModTex 'small_pistol_ammo_pack.png')),
            (E (Van '安保装备\.22 SR弹药（穿甲）.png') (ModTex 'small_pistol_ammo_p_pack.png')),
            (E (Van '安保装备\.22 SR弹药（非致命）.png') (ModTex 'small_pistol_ammo_nl_pack.png')),
            (E (Van '近战武器\铅管.png')             (ModTex 'pipe_weapon_pack.png')),
            (E (Van '近战武器\战斗匕首.png')         (ModTex 'combat_knife_pack.png')),
            (E (Van '近战武器\战斗砍刀.png')         (ModTex 'combat_machete_pack.png')),
            (E (Van '近战武器\厨刀.png')             (ModTex 'kitchen_knife_rack.png')),
            (E (Van '武器配件\10毫米弹匣.png')        (ModTex 'gun_magazine_case.png')),
            (E (Van '武器配件\红点瞄准镜.png')        (ModTex 'gun_rail_case.png')),
            (E (Van '武器配件\“守护者”枪托.png')     (ModTex 'gun_stock_barrel_case.png')),
            (E (Van '武器配件\共用配件图标.png')  (ModTex 'gun_special_case.png')),
            (E (Van '近战武器\眩晕警棍.png')         (ModTex 'stun_security_case.png')),
            (E (Van '近战武器\撬棍.png')       (ModTex 'crowbar_pack.png')),
            (E (Van '安保装备/12号霰弹.png') (ModTex 'shotgun_ammo_pack.png')),
            (E (Van '安保装备/12号霰弹（穿甲）.png') (ModTex 'shotgun_ammo_p_pack.png')),
            (E (Van '安保装备/12号霰弹（非致命）.png') (ModTex 'shotgun_ammo_nl_pack.png')),
            (E (Van '安保装备/25毫米弹壳.png') (ModTex 'casing_box_25_pack.png')),
            (E (Van '安保装备/25毫米弹头（高爆）.png') (ModTex 'projectile_25_pack.png')),
            (E (Van '安保装备/25毫米弹头（穿甲）.png') (ModTex 'projectile_25_ap_pack.png')),
            (E (Van '安保装备/25毫米弹头（低致命）.png') (ModTex 'projectile_25_nl_pack.png')),
            (E (Van '安保装备/25毫米弹头（高爆空炸）.png') (ModTex 'projectile_25_ab_pack.png')),
            (E (Van '安保装备/25毫米榴弹.png') (ModTex 'grenade_ammo_pack.png')),
            (E (Van '安保装备/25毫米榴弹（穿甲）.png') (ModTex 'grenade_ammo_p_pack.png')),
            (E (Van '安保装备/25毫米榴弹（低致命）.png') (ModTex 'grenade_ammo_nl_pack.png')),
            (E (Van '安保装备/25毫米榴弹（高爆空炸）.png') (ModTex 'grenade_ammo_s_pack.png')),
            (E (Van '杂项/闪光弹.png') (ModTex 'flashbang_grenade_pack.png')),
            (E (Van '杂项/烟雾弹.png') (ModTex 'smoke_grenade_pack.png')),
            (E (Van '远程武器/“解放者”3D打印手枪.png') (ModTex 'printed_gun_pack.png')),
            (E (Van '远程武器/哨兵3型。.png') (ModTex 'glock_receiver_pack.png')),
            (E (Van '远程武器/“和平使者”重型冲锋枪.png') (ModTex 'smg_pack.png')),
            (E (Van '远程武器/兰斯维尔左轮手枪.png') (ModTex 'revolver_pack.png')),
            (E (Van '远程武器/“巢火”紧凑型手枪.png') (ModTex 'handmade_pistol_pack.png')),
            (E (Van '安保装备/电击枪.png') (ModTex 'tazer_pack.png')),
            (E (Van '远程武器/“脉冲卫士”电击枪.png') (ModTex 'stun_gun_pack.png'))
        )
    }
)

$pageSize = 5
$renderedRecipeCount = 0
$catalogMeta = @{}
foreach ($cat in $catalogCategories) {
    $pageSprites = @()
    $allItems = @($cat.Items)
    $pageCount = [int][Math]::Ceiling($allItems.Count / [double]$pageSize)
    for ($pi = 0; $pi -lt $pageCount; $pi++) {
        $start = $pi * $pageSize
        $end = [Math]::Min($allItems.Count - 1, $start + $pageSize - 1)
        $entries = @($allItems[$start..$end])
        $renderedRecipeCount += $entries.Count
        $key = 'aw_' + $cat.Slug + '_p' + ($pi + 1)
        $dim = Render-CatalogImage $entries (Join-Path $paperOut ($key + '.png'))
        $pageSprites += @{ Key = $key; W = $dim.W; H = $dim.H; Hints = $dim.Hints }
    }
    $catalogMeta[$cat.Slug] = $pageSprites
}
$fontBadgeFixed.Dispose(); $fontGrid.Dispose()
if ($renderedRecipeCount -ne $catalogRecipes.Count) { throw "Catalog does not cover all active recipes" }
Write-Output "Rendered $renderedRecipeCount packing recipes across $($catalogCategories.Count) categories!"

# 4. Build native PaperBookData JSONs for zh-cn and en-us
function New-TabElements([string]$activeChapter, [string]$lang) {
    $tabs = if ($lang -eq 'zh-cn') {
        @(
            @('quickstart', '快速上手'),
            @('settings',   '设置'),
            @('catalog',    '配方图鉴')
        )
    } else {
        @(
            @('quickstart', 'Quick Start'),
            @('settings',   'Settings'),
            @('catalog',    'Catalog')
        )
    }
    $fs = if ($lang -eq 'zh-cn') { 9.5 } else { 8.2 }
    $els = @()
    for ($i = 0; $i -lt $tabs.Count; $i++) {
        $cid = $tabs[$i][0]; $lbl = $tabs[$i][1]
        $y = 58 + $i * 22
        $sp = if ($cid -eq $activeChapter) { 'artisan_workshop:aw_guide_side_tab_active' } else { 'artisan_workshop:aw_guide_side_tab' }
        $els += [ordered]@{ type='button'; id="chapter_$cid"; action="chapter_$cid"; sprite=$sp; x=314; y=$y; w=47; h=16 }
        $els += [ordered]@{ type='text'; id="chapter_${cid}_label"; text=$lbl; style='label'; x=314; y=$y; w=47; h=16; color='#F6EAD6'; fontSize=$fs; align='center'; valign='middle'; wrap=$false; raycast=$false }
    }
    return $els
}

function New-HeaderElements([string]$hdr, [string]$title) {
    return @(
        [ordered]@{ type='text'; id='header'; x=77; y=23; w=172.7; h=18; text=$hdr; style='header'; color='#355271'; fontSize=11.8; align='center'; valign='middle'; wrap=$false },
        [ordered]@{ type='text'; id='title';  x=32.6; y=50; w=261.9; h=17; text=$title; style='title'; color='#2B3340'; fontSize=10.4; align='center'; valign='middle'; wrap=$false }
    )
}

function New-Heading([string]$id, [string]$text, [double]$y, [double]$fs = 11.0, [double]$h = 18.0, [string]$color = '#355271') {
    return [ordered]@{ type='text'; id=$id; text=$text; style='section'; x=36; y=$y; w=258; h=$h; color=$color; fontSize=$fs; align='left'; valign='middle'; wrap=$true }
}

function New-Body([string]$id, [string]$text, [double]$y, [double]$h, [double]$fs = 8.4, [string]$color = '#373541') {
    return [ordered]@{ type='text'; id=$id; text=$text; style='body'; x=39.3; y=$y; w=253; h=$h; color=$color; fontSize=$fs; align='left'; valign='top'; wrap=$true }
}

function New-Figure([string]$id, [string]$spriteKey, [double]$y, [double]$maxW, [double]$maxH) {
    $im = [System.Drawing.Bitmap]::new([string](Join-Path $paperOut ($spriteKey + '.png')))
    $sw = $im.Width / 2.0; $sh = $im.Height / 2.0; $im.Dispose()
    $scale = [Math]::Min(1.0, [Math]::Min($maxW / $sw, $maxH / $sh))
    $dw = [Math]::Round($sw * $scale, 2)
    $dh = [Math]::Round($sh * $scale, 2)
    $x  = [Math]::Round(39.3 + (253.0 - $dw) / 2.0, 2)
    return [ordered]@{ type='image'; id=$id; sprite="artisan_workshop:$spriteKey"; x=$x; y=$y; w=$dw; h=$dh; fit='fit'; raycast=$false }
}

function Build-BookJson([string]$lang) {
    $isZh = ($lang -eq 'zh-cn')
    $hdrText = if ($isZh) { '匠作工坊手册' } else { 'Artisan Workshop Manual' }
    $bookTitle = if ($isZh) { '匠作工坊指南' } else { 'Artisan Workshop Guide' }
    $itemDesc = if ($isZh) { '记录打包机用法、工坊设置与全部配方图鉴。' } else { 'Covers the Packaging Machine, workshop settings, and an illustrated recipe catalog.' }
    $hintText = if ($isZh) { '在这里切换' } else { 'Switch here' }

    $chrome = @(
        [ordered]@{ type='button'; id='close'; action='close'; x=290; y=10; w=14; h=15 },
        [ordered]@{ type='button'; id='zoom'; action='zoom'; x=266.5; y=11; w=14; h=15 },
        [ordered]@{ type='button'; id='flip_left'; action='guide_flip_left'; x=124; y=380; w=16; h=16; sprite='paper_buttons_l_1' },
        [ordered]@{ type='button'; id='flip_right'; action='guide_flip_right'; x=176.25; y=380.5; w=14; h=15; sprite='paper_buttons1' },
        [ordered]@{ type='text'; id='page_indicator'; x=140.5675; y=374.25; w=32.865; h=25; text=''; style='page_number'; color='#79746E'; fontSize=17.5; align='center'; valign='middle'; wrap=$false; action='page_indicator' },
        [ordered]@{ type='text'; id='chapter_tab_hint'; x=239; y=28; w=52; h=15; text=$hintText; style='handwritten'; color='#355271'; fontSize=10.5; align='center'; valign='middle'; wrap=$false; raycast=$false; guideRotation=-15 },
        [ordered]@{ type='image'; id='chapter_tab_hint_arrow'; x=288; y=38; w=32; h=28; sprite='artisan_workshop:aw_guide_tab_hint_arrow'; fit='fit'; raycast=$false }
    )

    # Templates define the 3 active-tab states (and subsection templates reuse the catalog active tab)
    $templates = @(
        [ordered]@{ id='quickstart'; name=$(if($isZh){'快速上手'}else{'Quick Start'}); elements=(New-TabElements 'quickstart' $lang) },
        [ordered]@{ id='settings';   name=$(if($isZh){'设置'}else{'Settings'});          elements=(New-TabElements 'settings' $lang) },
        [ordered]@{ id='catalog';    name=$(if($isZh){'配方图鉴'}else{'Catalog'});       elements=(New-TabElements 'catalog' $lang) }
    )
    $subSlugs = @('sec_original', 'sec_vanilla') + @($catalogCategories | ForEach-Object { $_.Slug })
    foreach ($slug in $subSlugs) {
        $templates += [ordered]@{ id=$slug; name=$slug; elements=(New-TabElements 'catalog' $lang) }
    }

    $pages = @()

    # ----- CHAPTER 1: QUICK START (2 pages) -----
    if ($isZh) {
        $p1 = @(New-HeaderElements $hdrText '快速上手') + @(
            (New-Heading 'qs_h1' '获取与操作' 70 11.0 16),
            (New-Body 'qs_b1' "杰克逊博士首次上门时会带来一台打包机。错过后，可在打烊后到他店里购买。`n`n把散货放进左侧「投料」，点「打包」，从右侧「成品」取货。关闭「满包出货」时，可补货的包装只放一件也能出包。`n`n整包可出售或打开取货。材料包可拖到适用目标上逐件使用。搅拌机、熔炉、3D打印机等可接收材料包装。点右侧页签切章，点下方箭头翻页。" 90 128 8.6),
            (New-Figure 'qs_fig' 'aw_quick_start_flow' 236 253 128)
        )
        $p2 = @(New-HeaderElements $hdrText '快速上手') + @(
            (New-Heading 'qs_h2' '固定件数与混装' 72 11.0 16),
            (New-Body 'qs_b2' "同种鱼卵每盒 9 件，受精与未受精可混装。荧光莓每桶 9 个，鱼类边角料每堆 6 件。`n`n鲜肉、鱼片等包装按实际占格计算容量；开启「满包出货」后，须填满至少 90%。`n`n螺丝、线缆和打印耗材每包 24 件；电子元件、枪械零件、废金属、金属矿石、垃圾和金属锭每包 12 件。" 94 114 8.6),
            (New-Heading 'qs_h3' '扩容、投料与合成' 216 11.0 16),
            (New-Body 'qs_b3' "普通机也能扩容。把一份 3D 打印耗材和一块金属锭（极高纯度或以上）分两次拖到机身，两侧各加一行，最多加五行。只想打包时，请直接放进「投料」。`n`n净水药片和检测试纸可连瓶或试剂盒投入，空容器会自动清理。包装分三类：可打开还原（如厕纸、药品）、不可拆分（如大型滤水器、韧棉织物包）、可拆分但不还原（专业化学用品，拆开得大瓶试剂）。" 238 124 8.6)
        )
    } else {
        $p1 = @(New-HeaderElements $hdrText 'Quick Start') + @(
            (New-Heading 'qs_h1' 'Getting & Using the Machine' 70 10.5 16),
            (New-Body 'qs_b1' "Dr. Jackson brings a Packaging Machine on his first visit. If you miss it, buy one at his shop after closing.`n`nLoad Input on the left, press Pack and collect from Output on the right. With Full Pack Output off, refillable packs can ship with just one item.`n`nSell packs whole, open them or drag material packs onto compatible targets. The Blender, Furnace, 3D Printer and others accept material packs. Use the tabs for chapters and arrows for pages." 90 130 8.0),
            (New-Figure 'qs_fig' 'aw_quick_start_flow' 236 253 128)
        )
        $p2 = @(New-HeaderElements $hdrText 'Quick Start') + @(
            (New-Heading 'qs_h2' 'Fixed & Mixed Packing' 72 10.5 16),
            (New-Body 'qs_b2' "Box 9 roe of one species, fertilized or not. Pack 9 BloomBerries per bucket or 6 fish scraps per pile.`n`nPacks of fresh meat, fillets and similar items use occupied cells to measure capacity. Full Pack Output requires at least 90% fill.`n`nA pack holds 24 screws, wires or printer plastic, or 12 electronics, gun parts, scrap metal, metal ore, junk or metal ingots." 94 116 8.0),
            (New-Heading 'qs_h3' 'Expansion, Input & Crafting' 218 10.5 16),
            (New-Body 'qs_b3' "Standard mode: drag one unit of 3D printer filament and one Metal Ingot (Very High purity or better) onto the machine separately. Each pair adds a row to both grids, up to 5. To pack them, use Input instead.`n`nLoad water tablets or test strips in their containers; empties are cleared. Packs come in three types: openable and restorable (e.g. toilet paper, pills), non-unpackable (e.g. Large Water Filter, Kotton Fabric Bundle), and unpackable without restoring originals (Pro Chemical Supplies, opening into large bottles)." 240 124 8.0)
        )
    }
    $pages += [ordered]@{ template='quickstart'; guideChapter='quickstart'; guideRole='chapter'; elements=$p1 }
    $pages += [ordered]@{ template='quickstart'; guideChapter='quickstart'; guideRole='page';    elements=$p2 }

    # ----- CHAPTER 2: SETTINGS (4 pages) -----
    if ($isZh) {
        $s1 = @(New-HeaderElements $hdrText '打包形式') + @(
            (New-Body 'st_intro' 'Esc → 选项 → 匠作工坊。点「应用」生效；部分选项需重启游戏。' 70 28 8.0 '#355271'),
            (New-Heading 'st_op_h' '操作方式' 104 10.0 15),
            (New-Heading 'st_1' '· 双击包装（默认打开包装）' 123 9.3 14),
            (New-Body 'st_1b' "默认双击打开包装，可逐件取放；右键「激活」取出一件，「卸载」取出全部物品。`n选择「拆开包装」后，双击即可全部取出。库存放不下的物品会留在包内，腾出空位后可继续取出。" 139 54 8.2),
            (New-Heading 'st_2' '· 取空后销毁包装（默认开启）' 198 9.3 14),
            (New-Body 'st_2b' "关闭后，取出或用完最后一件物品时会保留空包装，可以补货再用。" 214 32 8.2)
        )
        $s1b = @(New-HeaderElements $hdrText '打包形式') + @(
            (New-Heading 'st_opt_h' '显示与优化' 72 9.4 16 '#853737'),
            (New-Heading 'st_3' '· 包装数量角标（默认开启）' 92 9.3 14 '#853737'),
            (New-Body 'st_3b' "在包装右下角显示剩余件数：按格混装达到 90% 时变橙，满包时变绿。未装满的包装可放回打包机「成品」，也可把同类物品拖到包上直接添加。" 108 62 8.2),
            (New-Heading 'st_4' '· 容器悬停估价（默认关闭 · 优化项）' 176 9.3 14 '#853737'),
            (New-Body 'st_4b' "缓存容器悬停时的估价结果，减少鼠标扫过包装、冰箱等容器时的卡顿。" 192 26 8.2),
            (New-Heading 'st_5' '· 容器按需估价（默认关闭 · 优化项）' 224 9.3 14 '#853737'),
            (New-Body 'st_5b' "更强效的优化。悬停容器时按住左 Alt 才显示估价，议价报价不受影响。`n与上一项同时开启时，以本项为准。" 240 40 8.2)
        )
        $s2 = @(New-HeaderElements $hdrText '打包机硬核模式') + @(
            (New-Body 'hc_1' "默认关闭。在主菜单修改后进档生效；进档后修改需重启游戏。`n`n普通模式下打包机售价 150，「投料」与「成品」各为 18×10。开启硬核模式后售价提高至 550，两侧均从 6×6 起步。`n`n· 供电：在「打包」按钮左侧装入电源（电池、电流转换器等均可），每成功出一包消耗 2 点电。`n· 扩容：将任意纯度的金属锭拖到机身上，每次消耗 1 锭，两侧同步扩容，共 8 次升至 18×10。第 4 次与第 8 次各增加 2 行，其余各增加 2 列。" 70 144 8.2),
            (New-Figure 'hc_fig' 'aw_hardcore_upgrades' 232 253 88),
            (New-Body 'hc_warn' "切换提醒：开启或关闭硬核模式前，请先清空所有打包机的「投料」、「成品」与电池槽（若有说明书一并取出），再保存存档。" 326 42 8.2 '#853737')
        )
        $s3 = @(New-HeaderElements $hdrText '其他工坊功能') + @(
            (New-Heading 'ot_h1' '即时生效（点「应用」立即生效）' 70 9.8 15),
            (New-Body 'ot_b1' "· 化学制剂成型机整包配方（默认开启）`n在原版「输出」旁提供独立的「工坊制作」按钮，可整包压制药片瓶、药粉瓶与联装注射器。`n关闭时暂停整包并保留选择，重新开启后恢复。" 88 50 8.2),
            (New-Heading 'ot_h2' '进档前生效（均默认关闭，进档后修改需重启）' 144 9.6 15),
            (New-Body 'ot_b2' "· 「至纯级」纯度分级：100% 纯度的药品和咖啡可评为「至纯级」，估价 +250% 并归为奢侈品。`n`n· 山奈德片与避孕药制作：开启两套制药流程与配方便签。关闭前请先清理存档中相关物品与液体。`n`n· 大容量滤水容器：为水桶增加 2 个滤水器槽，为储水罐增加 3 个。关闭前请先取出已装滤水器。`n`n· RAS 水箱扩容：可用废金属或金属锭将 RAS 水箱扩至最高 50 L。关闭后已扩出的容量仍会保留。" 162 196 8.2)
        )
    } else {
        $s1 = @(New-HeaderElements $hdrText 'Packing Modes') + @(
            (New-Body 'st_intro' 'Esc → Options → Artisan Workshop. Select Apply; some options need a restart.' 70 30 7.5 '#355271'),
            (New-Heading 'st_op_h' 'Controls' 106 9.6 15),
            (New-Heading 'st_1' '· Double-Click a Pack (Default: Open Pack)' 125 8.9 14),
            (New-Body 'st_1b' "By default, double-click a pack to take out or add items. Activate takes out one item; Unload takes out all.`nSelect Unpack to take out all items on double-click. Items that do not fit in your inventory stay inside; free up space to take out the rest." 141 62 7.6),
            (New-Heading 'st_2' '· Discard Empty Packs (On)' 208 8.9 14),
            (New-Body 'st_2b' "Turn off to keep empty packs after taking or using the last item. Refill them later." 224 34 7.6)
        )
        $s1b = @(New-HeaderElements $hdrText 'Packing Modes') + @(
            (New-Heading 'st_opt_h' 'Display & Performance' 72 8.9 16 '#853737'),
            (New-Heading 'st_3' '· Pack Count Badge (On)' 92 8.8 14 '#853737'),
            (New-Body 'st_3b' "Shows the remaining count at the bottom right: grid packs turn orange at 90%, full packs green. Put partial packs back in the Packaging Machine's Output, or drop matching items onto a pack to add them." 108 82 7.5),
            (New-Heading 'st_4' '· Container Tooltip Values (Off · Performance)' 196 8.8 14 '#853737'),
            (New-Body 'st_4b' "Caches container value tooltips to reduce lag when hovering over packs, fridges, and containers." 212 28 7.6),
            (New-Heading 'st_5' '· Container Estimates on Demand (Off · Performance)' 246 8.8 14 '#853737'),
            (New-Body 'st_5b' "Stronger optimization. Hold Left Alt while hovering to show estimated value; barter quotes still display normally.`nOverrides the option above when both are enabled." 262 46 7.6)
        )
        $s2 = @(New-HeaderElements $hdrText 'Hardcore Packaging') + @(
            (New-Body 'hc_1' "Off by default. Main menu changes apply on load; in-game changes require restarting.`n`nStandard mode costs 150 with 18×10 grids. Hardcore mode costs 550 and starts at 6×6 on both sides.`n`n· Power: Insert a battery or power source (including Current Converter) left of Pack; each pack uses 2 power.`n· Upgrades: Drag any Metal Ingot onto the machine (1 per upgrade, 8 times to 18×10). Steps 4 and 8 add 2 rows; the rest add 2 columns." 70 144 7.7),
            (New-Figure 'hc_fig' 'aw_hardcore_upgrades' 232 253 88),
            (New-Body 'hc_warn' "Before Switching: Empty Input, Output, and Battery slots (and remove the guide if slotted) on every Packaging Machine, then save." 326 42 7.8 '#853737')
        )
        $s3 = @(New-HeaderElements $hdrText 'Other Features') + @(
            (New-Heading 'ot_h1' 'Immediate (on Apply)' 70 9.6 15),
            (New-Body 'ot_b1' "· Chem Finisher Pack Recipes (On)`nAdds a separate Workshop Craft button beside vanilla Output for pill bottles, powder bottles, and injector packs.`nTurning this off pauses packs and keeps your selection." 88 52 7.7),
            (New-Heading 'ot_h2' 'Before Loading Save (All Off; Restart In-Game)' 144 9.2 15),
            (New-Body 'ot_b2' "· Absolute Pure Grade: 100% pure medicine and coffee can earn Absolute Pure (+250% value, Luxury tag).`n`n· Zyanide & Birth Control Crafting: Enables both crafting chains and recipe notes. Clear related items and liquids before disabling.`n`n· Multi-Filter Water Containers: Adds 2 filter slots to the Jug of Water and 3 to the Water Tank. Remove filters before disabling.`n`n· RAS Water Tank Expansion: Expand the RAS Water Tank up to 50 L with Scrap Metal or Metal Ingots. Existing capacity stays if disabled." 162 196 7.7)
        )
    }
    $pages += [ordered]@{ template='settings'; guideChapter='settings'; guideRole='chapter'; elements=$s1 }
    $pages += [ordered]@{ template='settings'; guideChapter='settings'; guideRole='page';    elements=$s1b }
    $pages += [ordered]@{ template='settings'; guideChapter='settings'; guideRole='page';    elements=$s2 }
    $pages += [ordered]@{ template='settings'; guideChapter='settings'; guideRole='page';    elements=$s3 }

    # ----- CHAPTER 3: CATALOG (TOC + 1. Original + 2. Vanilla + 3..10 Packing) -----
    $tocItems = @(
        @('sec_original',   $(if($isZh){'1. 原创物品'}else{'1. Original Items'})),
        @('sec_vanilla',    $(if($isZh){'2. 原版物品配方'}else{'2. Vanilla Item Recipes'})),
        @('sec_food',       $(if($isZh){'3. 食品（17）'}else{'3. Food (17)'})),
        @('sec_drinks',     $(if($isZh){'4. 饮品（14）'}else{'4. Drinks (14)'})),
        @('sec_produce',    $(if($isZh){'5. 农产品（8）'}else{'5. Produce (8)'})),
        @('sec_farming',    $(if($isZh){'6. 种植与发酵原料（12）'}else{'6. Farming & Brewing (12)'})),
        @('sec_household',  $(if($isZh){'7. 日用品（16）'}else{'7. Household (16)'})),
        @('sec_water',      $(if($isZh){'8. 净水用品（6）'}else{'8. Water Supplies (6)'})),
        @('sec_medical',    $(if($isZh){'9. 药品与医疗用品（24）'}else{'9. Medical (24)'})),
        @('sec_industrial', $(if($isZh){'10. 工业材料（19）'}else{'10. Industrial Materials (19)'})),
        @('sec_weapons',    $(if($isZh){'11. 武器与弹药（38）'}else{'11. Weapons & Ammunition (38)'}))
    )
    $tocEls = @(New-HeaderElements $hdrText $(if($isZh){'目录'}else{'Index'}))
    $tocIntro = if ($isZh) {
        "点击分类直达该类首页，底部箭头可翻阅全部图鉴。`n蓝色数字表示件数，红色九宫格表示总格数。括号内的物品可单独装，也可混装。"
    } else {
        "Select a category to jump to its first page, or use the bottom arrows to browse.`nBlue shows item count. The red grid shows total slots. Items in a brace can be packed separately or mixed."
    }
    $tocEls += (New-Body 'toc_intro' $tocIntro 70 40 $(if($isZh){8.1}else{7.6}) '#355271')
    $tocRows = [int][Math]::Ceiling($tocItems.Count / 2.0)
    for ($ti = 0; $ti -lt $tocItems.Count; $ti++) {
        $slug = $tocItems[$ti][0]; $label = $tocItems[$ti][1]
        $col = if ($ti -lt $tocRows) { 0 } else { 1 }
        $row = $ti % $tocRows
        $bx = if ($col -eq 0) { 39.3 } else { 169.3 }
        $by = 124 + $row * 40
        $bw = 122; $bh = 30
        $tocEls += [ordered]@{ type='button'; id="toc_btn_$slug"; action="section_$slug"; sprite='artisan_workshop:aw_guide_text_link'; x=$bx; y=$by; w=$bw; h=$bh }
        $tocEls += [ordered]@{ type='text'; id="toc_lbl_$slug"; text=$label; style='section'; x=($bx + 4); y=$by; w=($bw - 8); h=$bh; color='#355271'; fontSize=$(if($isZh){9.2}else{8.0}); align='left'; valign='middle'; wrap=$true; raycast=$false }
    }
    $pages += [ordered]@{ template='catalog'; guideChapter='catalog'; guideRole='chapter'; elements=$tocEls }

    # 1. Original Items (sec_original)
    if ($isZh) {
        $origEls = @(New-HeaderElements $hdrText '1. 原创物品') + @(
            (New-Body 'orig_txt' "· 打包机：杰克逊博士出售，见「快速上手」。`n· 咖啡：化学制剂成型机放入含水和咖啡因的容器，在「工坊配方」中选择。无杂质时每杯用水 125 mL、咖啡因 75 mL，其他液体会降低纯度。`n· 不可拆分合成品：继承原料的液体、味道、热度、违禁及全食物热量；耐久按原料合计折算（滤水器/自净设备/韧棉 1.5 倍、芦苇滤芯 8/7 倍、海德拉净水器 +15%）。`n· 专业化学用品：拆开得大瓶试剂，不还原原件（承接整包热度）。`n· 炉渣回收芯片（需开启「山奈德片与避孕药制作」）：打烊后在杰克逊博士店里购买；装入熔炉，炼金属矿石时产出黄晶炉渣。" 70 168 8.2),
            (New-Figure 'orig_fig' 'aw_original_items_coffee' 246 253 118)
        )
    } else {
        $origEls = @(New-HeaderElements $hdrText '1. Original Items') + @(
            (New-Body 'orig_txt' "· Packaging Machine: sold by Dr. Jackson; see Quick Start.`n· Coffee: put a container of water and caffeine in the Chem Finisher and choose Coffee under Workshop Recipe. Without impurities, each cup uses 125 mL of water and 75 mL of caffeine. Other liquids lower purity.`n· Combined non-unpackables: carry liquids, taste, heat, contraband, and calories if all inputs are food; total durability scales by recipe (1.5× for filters/fabric, 8/7× for hydroreed, +15% for HydraTech).`n· Pro Chemical Supplies: unpack into large bottles instead of the originals (bottles carry pack heat).`n· Slag Recovery Chip (Zyanide & Birth Control Crafting): sold by Jackson after closing; in a furnace, Metal Ore also yields slag." 70 170 7.5),
            (New-Figure 'orig_fig' 'aw_original_items_coffee' 246 253 118)
        )
    }
    $pages += [ordered]@{ template='sec_original'; guideChapter='catalog'; guideRole='subsection'; elements=$origEls }

    # 2. Vanilla Item Recipes (sec_vanilla: text + dedicated full-page flowchart!)
    if ($isZh) {
        $vanTxtEls = @(New-HeaderElements $hdrText '2. 原版物品配方') + @(
            (New-Body 'van_note' "以下流程需开启「山奈德片与避孕药制作」；开门营业后顾客柜台也会发放对应配方便签（流程图见下一页）。" 70 30 8.0 '#853737'),
            (New-Heading 'van_h1' '山奈德片' 104 10.2 16),
            (New-Body 'van_b1' "1. 熔炉装入炉渣回收芯片，冶炼金属矿石得黄晶炉渣。`n2. 搅拌炉渣，按黄晶粉体积等量加酸，85–95°C 萃取。`n3. 降至 45–55°C 加碱，中和残酸后须有与萃取液等量的碱。`n4. 韧棉织物过滤并蒸发至干，化学制剂成型机成型（0.6 mL/片，整瓶 4.8 mL）。" 122 104 8.2),
            (New-Heading 'van_h2' '避孕药' 232 10.2 16),
            (New-Body 'van_b2' "1. 搅拌酵母（2 mL）或超级酵母（4 mL），另备含植物质加工液（如食用帽菇）。`n2. 植物质与酵母成分按约 8∶1 混合，28–40°C 发酵得甾体中间体。`n3. 同容器升温至 45–55°C 转制为避孕药成分。`n4. 普通滤水器过滤并蒸发至干，化学制剂成型机成型（0.1 mL/片，整瓶 0.8 mL）。" 250 112 8.2)
        )
        $vanFigEls = @(New-HeaderElements $hdrText '2. 原版物品配方 · 流程') + @(
            (New-Figure 'van_fig' 'aw_vanilla_drug_recipes' 108 253 240)
        )
    } else {
        $vanTxtEls = @(New-HeaderElements $hdrText '2. Vanilla Item Recipes') + @(
            (New-Body 'van_note' "Requires Zyanide & Birth Control Crafting. Opening the shop also delivers formula notes on the counter (flowchart on next page)." 70 30 7.6 '#853737'),
            (New-Heading 'van_h1' 'Zyanide Pills' 104 9.8 16),
            (New-Body 'van_b1' "1. Fit a Slag Recovery Chip in a furnace and smelt Metal Ore for Yellow Crystal Slag.`n2. Blend slag, match powder volume with acid, and extract at 85–95°C.`n3. Cool to 45–55°C and add base to match extract volume after neutralizing acid.`n4. Filter with kotton fabric, dry in evaporator, press in Chem Finisher (0.6 mL/pill)." 122 106 7.6),
            (New-Heading 'van_h2' 'Birth Control Pills' 234 9.8 16),
            (New-Body 'van_b2' "1. Blend Yeast (2 mL) or Super Yeast (4 mL); prepare plant matter liquid (e.g. meal caps).`n2. Mix plant matter and yeast component at ~8:1; ferment at 28–40°C.`n3. Heat the same container to 45–55°C to convert into contraceptive.`n4. Filter with a standard water filter, dry in evaporator, press (0.1 mL/pill)." 252 110 7.6)
        )
        $vanFigEls = @(New-HeaderElements $hdrText '2. Vanilla Recipes · Flow') + @(
            (New-Figure 'van_fig' 'aw_vanilla_drug_recipes' 108 253 240)
        )
    }
    $pages += [ordered]@{ template='sec_vanilla'; guideChapter='catalog'; guideRole='subsection'; elements=$vanTxtEls }
    $pages += [ordered]@{ template='catalog';     guideChapter='catalog'; guideRole='page';       elements=$vanFigEls }

    # Packing catalog illustrations
    $catNum = 3
    foreach ($cat in $catalogCategories) {
        $sprites = $catalogMeta[$cat.Slug]
        $catTitleBase = if ($isZh) { "$catNum. $($cat.Zh)" } else { "$catNum. $($cat.En)" }
        for ($pi = 0; $pi -lt $sprites.Count; $pi++) {
            $sp = $sprites[$pi]
            $pageTitle = if ($sprites.Count -gt 1) { "$catTitleBase ($($pi + 1)/$($sprites.Count))" } else { $catTitleBase }
            $figEl = New-Figure ($sp.Key + '_img') $sp.Key 76 253 284
            # Vertically center the figure cleanly inside [76..364]
            $figEl.y = [Math]::Round(76 + (288.0 - $figEl.h) / 2.0, 2)
            $pgEls = @(New-HeaderElements $hdrText $pageTitle) + @($figEl)
            foreach ($hint in $sp.Hints) {
                $scale = $figEl.w / $sp.W
                $text = $familyHints[$hint.Id][$(if ($isZh) { 0 } else { 1 })]
                $pgEls += [ordered]@{
                    type='text'; id=('mix_' + $hint.Id); text=$text; style='section'
                    x=[Math]::Round($figEl.x + ($hint.X - 74) * $scale, 2)
                    y=[Math]::Round($figEl.y + ($hint.Y - 56) * $scale, 2)
                    w=[Math]::Round(148 * $scale, 2); h=[Math]::Round(48 * $scale, 2)
                    color='#355271'; fontSize=[Math]::Round(15 * $scale, 2)
                    align='center'; valign='bottom'; wrap=$true; raycast=$false
                }
            }
            $pages += [ordered]@{
                template     = $(if ($pi -eq 0) { $cat.Slug } else { 'catalog' })
                guideChapter = 'catalog'
                guideRole    = $(if ($pi -eq 0) { 'subsection' } else { 'page' })
                elements     = $pgEls
            }
        }
        $catNum++
    }

    $book = [ordered]@{
        id           = 'workshop_guide'
        title        = $bookTitle
        background   = 'notebook_manual'
        designWidth  = 314
        designHeight = 402
        width        = 628
        height       = 804
        item         = [ordered]@{
            id          = 'artisan_workshop_guide'
            name        = $bookTitle
            description = $itemDesc
            sprite      = 'workshop_guide'
            value       = 0
            important   = $false
        }
        chrome    = $chrome
        templates = $templates
        pages     = $pages
    }
    return ($book | ConvertTo-Json -Depth 12)
}

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
$zhJson = Build-BookJson 'zh-cn'
$enJson = Build-BookJson 'en-us'
[IO.File]::WriteAllText((Join-Path $booksOut 'zh-cn\workshop_guide.json'), $zhJson, $utf8NoBom)
[IO.File]::WriteAllText((Join-Path $booksOut 'en-us\workshop_guide.json'), $enJson, $utf8NoBom)
Write-Output ("Generated zh-cn ({0} B) & en-us ({1} B) workshop_guide.json OK!" -f $zhJson.Length, $enJson.Length)
