param(
    [Parameter(Mandatory)]
    [string]$ManagedPath
)

$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $ManagedPath 'DseCecil.dll')

function Get-NativeMethod($Type, [string]$Name, [string]$Signature) {
    $checkSignature = $PSBoundParameters.ContainsKey('Signature')
    $matches = @($Type.Methods | Where-Object {
        $_.Name -ceq $Name -and (!$checkSignature -or
            (($_.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join ',') -ceq $Signature)
    })
    if ($matches.Count -ne 1 -or !$matches[0].HasBody) {
        throw "Expected one native method body for $($Type.FullName)::$Name ($Signature)."
    }
    $matches[0]
}

function Find-Calls($Code, [string]$Target, [string]$Signature, [string]$GenericArgument) {
    for ($index = 0; $index -lt $Code.Count; $index++) {
        $instruction = $Code[$index]
        if ($instruction.OpCode.Code -notin 'Call', 'Callvirt') { continue }
        $method = $instruction.Operand
        if ("$($method.DeclaringType.FullName)::$($method.Name)" -cne $Target) { continue }
        if ($Signature -and (($method.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join ',') -cne $Signature) {
            continue
        }
        if ($GenericArgument -and ($method -isnot [DseCecil.GenericInstanceMethod] -or
            $method.GenericArguments.Count -ne 1 -or $method.GenericArguments[0].FullName -cne $GenericArgument)) {
            continue
        }
        $index
    }
}

function Confirm-Anchor([bool]$Fits, [string]$Contract) {
    if (!$Fits) { throw "Artisan Workshop native anchor changed: $Contract" }
}

function Find-NativeCallback($Factory, [string]$Anchor) {
    $callbacks = @($Factory.Body.Instructions |
        Where-Object { $_.OpCode.Code -eq 'Ldftn' } |
        ForEach-Object { $_.Operand.Resolve() } |
        Sort-Object FullName -Unique |
        Where-Object { $_.HasBody -and @(Find-Calls $_.Body.Instructions $Anchor).Count -gt 0 })
    Confirm-Anchor ($callbacks.Count -eq 1) "$($Factory.Name) must define one callback calling $Anchor"
    $callbacks[0]
}

function Test-TooltipEstimate($Body, [string]$ValueSignature, [bool]$CachedHover) {
    $code = $Body.Instructions
    $calls = @(Find-Calls $Code 'GameItem::GetCurrentValue' -Signature $ValueSignature)
    $arguments = @('Ldarg_0', 'Ldc_I4_0', 'Ldc_I4_1', 'Ldc_I4_1', 'Ldc_I4_0', 'Ldc_I4_0', 'Conv_I8')
    $expectedCalls = if ($CachedHover) { 1 } else { 3 }
    Confirm-Anchor ($calls.Count -eq $expectedCalls -and $calls[0] -ge $arguments.Count) 'basic tooltip estimate call count'
    foreach ($call in $calls) {
        $before = ($Code[($call - $arguments.Count)..($call - 1)] | ForEach-Object { $_.OpCode.Code }) -join ','
        Confirm-Anchor ($Code[$call].OpCode.Code -eq 'Call' -and $before -ceq ($arguments -join ',')) 'basic tooltip estimate arguments'
    }
    if ($CachedHover) {
        Test-CachedTooltipEstimate $Body $calls[0] $arguments.Count
        return
    }
    $first, $second, $third = $calls
    $secondStart = $second - $arguments.Count
    $estimateLabel = $third - $arguments.Count - 5
    $base = @(Find-Calls $Code 'GameItem::GetBaseValue')
    Confirm-Anchor ($first + 4 -lt $secondStart -and $second + 1 -lt $estimateLabel -and
        $third + 6 -lt $Code.Count -and $Code[$first + 1].OpCode.Code -in 'Brfalse', 'Brfalse_S' -and
        $Code[$second + 1].OpCode.Code -in 'Brfalse', 'Brfalse_S' -and
        $Code[$first + 2].OpCode.Code -eq 'Ldloc_2' -and $Code[$first + 3].OpCode.Code -eq 'Ldloc_3' -and
        $Code[$estimateLabel].OpCode.Code -eq 'Ldstr' -and $Code[$estimateLabel].Operand -ceq 'mech_tooltip_est_value' -and
        $Code[$third + 1].OpCode.Code -eq 'Box' -and $Code[$third + 5].OpCode.Code -eq 'Ldarg_0' -and
        $Code[$third + 6].OpCode.Code -eq 'Call' -and ($third + 6) -in $base) 'basic tooltip estimate branch and base value'

    $compare = $Code[$first + 4]
    $entry = $Code[$secondStart]
    Confirm-Anchor ($compare.OpCode.Code -in 'Beq', 'Beq_S' -and $compare.Operand -eq $entry) 'basic tooltip repeated estimate entry'
    $branchTargets = @($Code | ForEach-Object { $_.Operand } | Where-Object { $_ -is [DseCecil.Cil.Instruction] })
    Confirm-Anchor (@($branchTargets | Where-Object { $_ -eq $entry }).Count -eq 1) 'basic tooltip single repeated estimate entry'
    $rewritten = $Code[($first - $arguments.Count)..($third + 6)]
    $inside = $rewritten | Select-Object -Skip 1 | Where-Object { $_ -ne $entry }
    Confirm-Anchor (@($inside | Where-Object { $_ -in $branchTargets }).Count -eq 0) 'basic tooltip has no other branch into the rewritten block'
    foreach ($handler in $Body.ExceptionHandlers) {
        $boundaries = @($handler.TryStart, $handler.TryEnd, $handler.FilterStart, $handler.HandlerStart,
            $handler.HandlerEnd, $handler.HandlerEnd.Previous)
        Confirm-Anchor (@($boundaries | Where-Object { $_ -in $rewritten }).Count -eq 0) 'basic tooltip has no exception boundaries in the rewritten block'
    }
}

function Test-CachedTooltipEstimate($Body, [int]$Call, [int]$ArgumentCount) {
    $code = $Body.Instructions
    $store = $code[$Call + 1]
    $load = $code[$Call + 2]
    $compare = $code[$Call + 6]
    Confirm-Anchor ($store.OpCode.Code -in 'Stloc', 'Stloc_S' -and
        $load.OpCode.Code -in 'Ldloc', 'Ldloc_S' -and $store.Operand -eq $load.Operand -and
        $store.Operand.VariableType.FullName -ceq 'System.Int64' -and
        $code[$Call + 3].OpCode.Code -in 'Brfalse', 'Brfalse_S' -and
        $code[$Call + 4].OpCode.Code -eq 'Ldloc_2' -and $code[$Call + 5].OpCode.Code -eq 'Ldloc_3' -and
        $Body.Variables[2].VariableType.FullName -ceq 'System.Int64' -and
        $Body.Variables[3].VariableType.FullName -ceq 'System.Int64' -and
        $compare.OpCode.Code -in 'Beq', 'Beq_S') 'cached tooltip estimate local and barter comparison'

    $line = $code.IndexOf($compare.Operand)
    Confirm-Anchor ($line -ge $Call + 8 -and $line + 12 -lt $code.Count -and
        $code[$line].OpCode.Code -eq 'Ldloc_1' -and $code[$line + 1].Operand -ceq 'mech_tooltip_est_value' -and
        ($line + 12) -in @(Find-Calls $code 'GameItem::GetBaseValue') -and
        $code[$line - 1].OpCode.Code -in 'Br', 'Br_S') 'cached tooltip estimate line'
    $purchase = $code.IndexOf($code[$line - 1].Operand)
    Confirm-Anchor ($purchase -ge $line + 13 -and $purchase + 3 -lt $code.Count -and
        $code[$purchase].OpCode.Code -in 'Ldloc', 'Ldloc_S', 'Ldloc_0', 'Ldloc_1', 'Ldloc_2', 'Ldloc_3' -and
        $code[$purchase + 1].OpCode.Code -in 'Brfalse', 'Brfalse_S' -and
        $code[$purchase + 3].Operand -ceq 'mech_tooltip_bought_at') 'cached tooltip purchase-history branch'

    $targets = @($code | ForEach-Object { $_.Operand } | Where-Object { $_ -is [DseCecil.Cil.Instruction] })
    $rewritten = $code[($Call - $ArgumentCount)..$purchase]
    $inside = $rewritten | Select-Object -Skip 1 | Where-Object { $_ -ne $code[$line] -and $_ -ne $code[$purchase] }
    Confirm-Anchor (@($targets | Where-Object { $_ -eq $code[$line] }).Count -eq 1 -and
        @($inside | Where-Object { $_ -in $targets }).Count -eq 0) 'cached tooltip has no other branch into the rewritten block'
    foreach ($handler in $Body.ExceptionHandlers) {
        $boundaries = @($handler.TryStart, $handler.TryEnd, $handler.FilterStart, $handler.HandlerStart,
            $handler.HandlerEnd, $handler.HandlerEnd.Previous)
        Confirm-Anchor (@($boundaries | Where-Object { $_ -in $rewritten }).Count -eq 0) 'cached tooltip has no exception boundaries in the rewritten block'
    }
}

$native = [DseCecil.ModuleDefinition]::ReadModule((Join-Path $ManagedPath 'Assembly-CSharp.dll'))
try {
    $itemValueSignature = 'System.Boolean,System.Boolean,System.Boolean,System.Boolean,System.Int64'
    $itemAndBoolean = 'GameItem,System.Boolean'

    # Packed cells use the same two callback phases as their loose counterparts.
    foreach ($anchor in @(
        @{ Type = 'MiscItemDirectory'; Factory = 'EnergyCreditBreeder'; Callback = 'onCycleEndEarlySlotItemFunc' },
        @{ Type = 'ToolDirectory'; Factory = 'CreateTurboBoosterAdv'; Callback = 'onCycleEndSlotItemFunc' }
    )) {
        $method = Get-NativeMethod ($native.GetType($anchor.Type)) $anchor.Factory -Signature ''
        $hooks = @($method.Body.Instructions | Where-Object {
            $_.OpCode.Code -in 'Stfld','Call','Callvirt' -and
            $_.Operand.Name -in $anchor.Callback,("set_" + $anchor.Callback)
        })
        Confirm-Anchor ($hooks.Count -eq 1) "$($anchor.Factory) $($anchor.Callback)"
    }
    $null = Get-NativeMethod ($native.GetType('MachineHelper')) GetBatterySlot -Signature 'GameItem'

    $negotiation = $native.GetType('NegociationUIManager')
    $refresh = (Get-NativeMethod $negotiation RefreshNow -Signature '').Body.Instructions
    $signatureCalls = @(Find-Calls $refresh 'NegociationUIManager::BuildSignature' -Signature 'StoreClient')
    $rebuildCalls = @(Find-Calls $refresh 'NegociationUIManager::Rebuild' -Signature 'StoreClient')
    Confirm-Anchor ($signatureCalls.Count -eq 1 -and $rebuildCalls.Count -eq 1 -and
        $signatureCalls[0] -lt $rebuildCalls[0]) 'sealed preview refresh scope'
    $signatureBody = (Get-NativeMethod $negotiation BuildSignature -Signature 'StoreClient').Body.Instructions
    Confirm-Anchor (@(Find-Calls $signatureBody 'NegociationUIManager::GetRefusalLabel').Count -gt 0) 'sealed preview refusal label'
    $null = Get-NativeMethod ($native.GetType('PlayerStore')) CanSellThisItem -Signature $itemAndBoolean
    Write-Output 'Sealed preview: RefreshNow, BuildSignature, GetRefusalLabel, Rebuild and sale guard verified'

    $handlerType = $native.GetType('ItemTooltipHandler')
    $hover = (Get-NativeMethod $handlerType OnEventUpdate -Signature '').Body.Instructions
    $cachedHover = @(Find-Calls $hover 'ItemTooltipHandler::BuildOrReuseTooltip' -Signature 'TooltipListener').Count -eq 1
    if ($cachedHover) {
        $builder = Get-NativeMethod $handlerType BuildOrReuseTooltip -Signature 'TooltipListener'
        Confirm-Anchor ($builder.HasThis -and $builder.ReturnType.FullName -ceq 'RichText') 'cached hover builder signature'
        $hover = $builder.Body.Instructions
    }
    foreach ($target in 'GetTooltip', 'GetTooltipAdvanced') {
        $calls = @(Find-Calls $hover "TooltipListener::$target")
        Confirm-Anchor ($calls.Count -eq 1 -and $hover[$calls[0]].OpCode.Code -eq 'Callvirt') "item hover $target virtual call"
    }
    $tooltip = Get-NativeMethod ($native.GetType('GameItemElement')) GetTooltipBasic -Signature ''
    Test-TooltipEstimate $tooltip.Body $itemValueSignature $cachedHover

    $chemicalFactories = @('CreateSulfurBottle', 'CreateCatalyticCultureBottle', 'CreateSaltpeterBottle')
    $chemHelper = $native.GetType('PreBuildChemHelper')
    $nativeFactories = @($chemHelper.Methods | Where-Object { $_.Name -cin $chemicalFactories -and $_.Parameters.Count -eq 0 })
    if ($cachedHover -or $nativeFactories.Count -gt 0) {
        Confirm-Anchor ($nativeFactories.Count -eq $chemicalFactories.Count) 'chemical supply bottle factories'
        foreach ($name in $chemicalFactories) {
            $factory = Get-NativeMethod $chemHelper $name -Signature ''
            Confirm-Anchor ($factory.IsStatic -and $factory.ReturnType.FullName -ceq 'GameItem') "$name factory signature"
        }
    }

    $cartel = Get-NativeMethod ($native.GetType('StoreClientListCartel')) CreateCartelHandlerWeekly
    $delivery = Find-NativeCallback $cartel 'EmporiumEntry::GetCountersItems'
    Confirm-Anchor (@(Find-Calls $delivery.Body.Instructions 'EmporiumEntry::GetCountersItems').Count -eq 1) 'Cartel weekly counter scan'

    $furnace = Get-NativeMethod ($native.GetType('MachineFurnace')) Furnace
    $cycle = Find-NativeCallback $furnace 'IngotPurityHelper::SetPurityFromInput'
    Confirm-Anchor (@(Find-Calls $cycle.Body.Instructions 'GraphUtils::FindAllChildrenType' -GenericArgument GameItem).Count -eq 3) 'furnace ingredient searches'

    $printerType = $native.GetType('MachinePrinter')
    $progressType = $native.GetType('MachineProgressHelper')
    $printer = Get-NativeMethod $printerType Printer -Signature ''
    $printerCycle = Find-NativeCallback $printer 'MachinePrinter::CaptureIngotQuality'
    $traySignature = 'GameItem,System.Collections.Generic.List`1<GameItem>'
    $qualitySignature = "GameItem,$traySignature"
    $code = $printerCycle.Body.Instructions
    $check = @(Find-Calls $code 'MachineProgressHelper::HasRequiredAdditionalItems' -Signature $traySignature)
    $quality = @(Find-Calls $code 'MachinePrinter::CaptureIngotQuality' -Signature $qualitySignature)
    $debit = @(Find-Calls $code 'MachineProgressHelper::ConsumeRequiredAdditionalItems' -Signature $traySignature)
    Confirm-Anchor ($check.Count -eq 1 -and $quality.Count -eq 1 -and $debit.Count -eq 1 -and
        $check[0] -lt $quality[0] -and $quality[0] -lt $debit[0]) 'printer check, quality and debit in one cycle'
    $printerConsumers = @(
        (Get-NativeMethod $printerType CaptureIngotQuality -Signature $qualitySignature)
        (Get-NativeMethod $progressType ConsumeRequiredAdditionalItems -Signature $traySignature)
    )
    foreach ($consumer in $printerConsumers) {
        Confirm-Anchor (@(Find-Calls $consumer.Body.Instructions 'MachineProgressHelper::GetItemsToConsume' -Signature $traySignature).Count -eq 1) "printer selection in $($consumer.Name)"
    }

    $recycler = $native.GetType('RecyclerHelper')
    $recyclerStatus = 'recycler night interface absent'
    if ($recycler) {
        $night = Get-NativeMethod $recycler RunNight -Signature 'GameItem,GameSlotInventory,GameInventory,GameInventory,GameInventory'
        $enter = Get-NativeMethod $recycler MayEnterInput -Signature 'GameItem,GameInventory'
        $recipe = Get-NativeMethod $recycler FindRecipe -Signature 'GameItem'
        $code = $night.Body.Instructions
        $inputs = @(Find-Calls $code 'GameInventory::get_childItems' | Where-Object {
            $_ -gt 0 -and $code[$_ - 1].OpCode.Code -eq 'Ldarg_3' -and
            (@(Find-Calls $code 'System.Linq.Enumerable::ToList' -GenericArgument GameItem) -contains ($_ + 1))
        })
        Confirm-Anchor (!$night.HasThis -and !$enter.HasThis -and !$recipe.HasThis -and
            $inputs.Count -eq 1 -and @(Find-Calls $enter.Body.Instructions 'RecyclerHelper::FindRecipe').Count -eq 1) 'recycler night input sequence and paired admission'
        foreach ($call in 'RecyclerHelper::FindRecipe', 'GameItem::get_unitCount', 'RecyclerHelper::GetPortion',
            'GraphUtils::TryDestroyAll') {
            Confirm-Anchor (@(Find-Calls $code $call).Count -eq 1) "recycler night input call $call"
        }
        $getEnumerator = $code[$inputs[0] + 2]
        $store = $code[$inputs[0] + 3]
        Confirm-Anchor ($getEnumerator.Operand.Name -ceq 'GetEnumerator' -and
            $getEnumerator.Operand.DeclaringType.FullName.StartsWith('System.Collections.Generic.List') -and
            $store.OpCode.Code -in 'Stloc_S', 'Stloc' -and
            $store.Operand.VariableType.FullName.Contains('/Enumerator<GameItem>')) 'recycler list enumerator local'
        $addresses = @(for ($i = 0; $i -lt $code.Count; $i++) {
            if ($code[$i].Operand -is [DseCecil.Cil.VariableDefinition] -and
                $code[$i].Operand.Index -eq $store.Operand.Index -and $i -ne ($inputs[0] + 3)) {
                $i
            }
        })
        Confirm-Anchor ($addresses.Count -eq 3 -and
            @($addresses | Where-Object { $code[$_].OpCode.Code -notin 'Ldloca_S', 'Ldloca' }).Count -eq 0 -and
            $code[$addresses[0] + 1].Operand.Name -ceq 'get_Current' -and
            $code[$addresses[1] + 1].Operand.Name -ceq 'MoveNext' -and
            $code[$addresses[2] + 1].OpCode.Code -eq 'Constrained' -and
            $code[$addresses[2] + 2].Operand.FullName -ceq 'System.Void System.IDisposable::Dispose()') 'recycler current, move and dispose sequence'
        $recyclerStatus = 'recycler night lazy enumeration anchors verified'
    }

    $achievements = $native.GetType('AchievementTracker')
    $null = Get-NativeMethod $achievements CheckLabPure -Signature 'GameItem'
    $null = Get-NativeMethod $achievements Unlock -Signature 'System.String'

    # The pack postfix turns the game's last no into a yes. It tells that no from the refusal and the
    # contraband-only customer; another no would need the same exclusion.
    $buying = (Get-NativeMethod ($native.GetType('StoreClient')) IsClientBuyingThisItem $itemAndBoolean).Body.Instructions
    $refusal = @(Find-Calls $buying 'StoreClient::IsClientRefusingItem' -Signature $itemAndBoolean)
    $noAnswers = @(for ($index = 0; $index + 1 -lt $buying.Count; $index++) {
        if ($buying[$index].OpCode.Code -eq 'Ldc_I4_0' -and $buying[$index + 1].OpCode.Code -eq 'Ret') { $index }
    })
    $contraband = @(for ($index = 0; $index -lt $buying.Count; $index++) {
        if ($buying[$index].OpCode.Code -eq 'Ldstr' -and $buying[$index].Operand -ceq 'ALL_TYPE_EXCEPT_CONTRABAND') { $index }
    })
    Confirm-Anchor ($refusal.Count -eq 1 -and $contraband.Count -eq 1 -and $noAnswers.Count -eq 3 -and
        $refusal[0] -lt $noAnswers[0] -and $contraband[0] -lt $noAnswers[1]) 'customer says no only on refusal, the contraband rule and no match'

    $childSignature = 'System.Boolean,System.Boolean,System.Boolean,System.Boolean'
    $gameItemType = $native.GetType('GameItem')
    $childValue = Get-NativeMethod $gameItemType GetCurrentChildValue $childSignature
    Confirm-Anchor (!$childValue.IsStatic -and $childValue.Parameters[3].Name -ceq 'inheritClientMods' -and
        @(Find-Calls $childValue.Body.Instructions 'GameItem::GetCurrentValue' -Signature $itemValueSignature).Count -eq 1) 'nested child value call and inherited client mods argument'

    $pricingMethods = @(
        @{ Type = $gameItemType; Name = 'GetOwnDealFactor'; Signature = ''; Return = 'System.Double'; Static = $false }
        @{ Type = $native.GetType('WaterHelper'); Name = 'GetContainerSalePrice'; Signature = 'GameItem'; Return = 'System.Int32'; Static = $true }
        @{ Type = $native.GetType('WaterHelper'); Name = 'IsShellWearFeature'; Signature = 'ItemFeature'; Return = 'System.Boolean'; Static = $true }
        @{ Type = $native.GetType('StoreEventManager'); Name = 'GetActiveEventsForPricing'; Signature = ''; Return = @('System.Collections.Generic.IReadOnlyList`1<StoreEvent>', 'System.Collections.Generic.List`1<StoreEvent>'); Static = $false }
    )
    $pricingPresent = @($pricingMethods | Where-Object { $_.Name -cin $_.Type.Methods.Name })
    Confirm-Anchor ($pricingPresent.Count -in 0, $pricingMethods.Count) 'shared sealed pricing contract'
    if ($pricingPresent.Count -gt 0) {
        foreach ($contract in $pricingPresent) {
            $method = Get-NativeMethod $contract.Type $contract.Name -Signature $contract.Signature
            Confirm-Anchor ($method.ReturnType.FullName -cin $contract.Return -and
                $method.IsStatic -eq $contract.Static) "sealed pricing $($contract.Name) signature"
        }
        $null = Get-NativeMethod $gameItemType RemoveRestrictedFeature -Signature ''
    }
    $null = Get-NativeMethod ($native.GetType('PermitHelper')) ApplyRestrictedFeature -Signature 'GameItem'
    $null = Get-NativeMethod ($native.GetType('PlayerStore')) AcceptBarter -Signature ''
    $null = Get-NativeMethod ($native.GetType('BarterOffer')) IsBarterAcceptable -Signature ''
    $null = Get-NativeMethod ($native.GetType('ContrabandHelper')) GetSeizedItems -Signature 'System.Collections.Generic.List`1<GameItem>'
    $null = Get-NativeMethod ($native.GetType('ContrabandHelper')) DisposeContraband -Signature 'System.Collections.Generic.List`1<GameItem>'

    $decode = (Get-NativeMethod ($native.GetType('SaveManager')) DecodeNodesInternal).Body.Instructions
    $restore = @(Find-Calls $decode 'StorageExpansionHelper::RestoreTabs')
    $attach = @(Find-Calls $decode 'GameInventory::UncheckedAccept')
    Confirm-Anchor ($restore.Count -eq 1 -and $attach.Count -ge 1 -and $restore[0] -lt $attach[0]) 'restore expanded tabs before attaching saved children'

    $dragType = $native.GetType('ItemMouseDragHandler')
    $drag = (Get-NativeMethod $dragType Drag -Signature 'UnityEngine.Vector3').Body.Instructions
    foreach ($field in 'lastItem', 'isDragging') {
        Confirm-Anchor (@($dragType.Fields | Where-Object { $_.Name -ceq $field }).Count -eq 1) "upgrade material drag field $field"
    }
    Confirm-Anchor (@(Find-Calls $drag 'OverlayHandler::ShowTooltip').Count -gt 0) 'drag tooltip before expansion postfix'
    $drop = (Get-NativeMethod $dragType EndDrag -Signature 'System.Boolean').Body.Instructions
    $load = @(Find-Calls $drop 'GameItem::MayHaveValidInventorySlot' -Signature 'GameItem')
    $target = @(Find-Calls $drop 'GameItem::Target' -Signature 'GameItem')
    Confirm-Anchor ($load.Count -eq 1 -and $target.Count -eq 1 -and $load[0] -lt $target[0]) 'body loading before using materials on the machine'
    $materials = $native.GetType('MaterialDirectory')
    Confirm-Anchor ((Get-NativeMethod $materials PrinterPlastic -Signature '').ReturnType.FullName -ceq 'GameItem') 'printer plastic factory'
    $item = $native.GetType('GameItem')
    $mouse = $native.GetType('ItemMouseDoubleClickHandler')
    $doubleClick = (Get-NativeMethod $mouse DoubleClickAction -Signature 'GameItem,UnityEngine.Vector2').Body.Instructions
    $clickSignature = 'GameItem,UnityEngine.Vector2,System.Boolean,System.Boolean'
    Confirm-Anchor (@(Find-Calls $doubleClick 'ItemMouseDoubleClickHandler::ClickAction' -Signature $clickSignature).Count -eq 1) 'native double-click action'
    $release = (Get-NativeMethod $mouse OnEventRelease).Body.Instructions
    Confirm-Anchor (@(Find-Calls $release 'ItemMouseDoubleClickHandler::ClickAction' -Signature $clickSignature).Count -eq 1) 'native single-click release action'
    $click = (Get-NativeMethod $mouse ClickAction -Signature $clickSignature).Body.Instructions
    foreach ($action in 'MayActivateSlotItem', 'CanActivateSlotItem', 'ActivateSlotItem') {
        Confirm-Anchor (@(Find-Calls $click "GameItem::$action").Count -ge 1) "sealed withdrawal activation route through $action"
    }
    foreach ($use in 'MayTarget', 'CanTarget', 'Target') {
        $code = (Get-NativeMethod $item $use -Signature 'GameItem').Body.Instructions
        $callback = switch ($use) {
            'MayTarget' { 'mayThisTargetItemFunc' }
            'CanTarget' { 'canThisTargetItemFunc' }
            'Target' { 'onItemTargetThisFunc' }
        }
        Confirm-Anchor (@(Find-Calls $code "GameItemFunc::get_$callback").Count -eq 1) "upgrade item route through $use"
    }
    $select = (Get-NativeMethod ($native.GetType('ItemSelectHandler')) OnEventUpdate).Body.Instructions
    Confirm-Anchor (@(Find-Calls $select 'ItemBehaviourManager::TargetTooltip' -Signature 'GameItem,GameItem').Count -eq 1) 'selected upgrade material tooltip route'

    $mayMod = Get-NativeMethod ($native.GetType('GunModHelper')) MayModGun -Signature 'GameItem'
    Confirm-Anchor ($mayMod.IsStatic -and $mayMod.ReturnType.FullName -eq 'System.Boolean') 'packed firearm modification guard'
    $wine = $native.GetType('WineHelper')
    $bottle = Get-NativeMethod ($native.GetType('WineDirectory')) WineBottle -Signature ''
    Confirm-Anchor (@(Find-Calls $bottle.Body.Instructions 'WineHelper::InitWineBottle').Count -eq 1) 'wine bottle initialization'
    foreach ($name in 'IsFinishedWine', 'GetWineQualityTier', 'CanModifyLiquid') {
        $null = Get-NativeMethod $wine $name -Signature 'GameItem'
    }
    $initBottle = Get-NativeMethod $wine InitWineBottle -Signature 'GameItem'
    Confirm-Anchor (@($initBottle.Body.Instructions | Where-Object { $_.Operand -like '*::onLoaded' -or $_.Operand -like '*::set_onLoaded(*' }).Count -gt 0) 'wine bottle native load callback'

    $buyerChecksPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\SealedBuyerChecks.cs'
    $buyerChecksSource = Get-Content -LiteralPath $buyerChecksPath -Raw -Encoding UTF8
    $factoryBlock = [regex]::Match($buyerChecksSource, 'AuditedBuyerFactories\s*=\s*new\s+Dictionary<string,\s*MethodInfo>[^{]*\{(.*?)\};', [System.Text.RegularExpressions.RegexOptions]::Singleline)
    Confirm-Anchor $factoryBlock.Success 'AuditedBuyerFactories declaration'
    $auditedMatches = [regex]::Matches($factoryBlock.Groups[1].Value, '\["([^"]+)"\]\s*=\s*AccessTools\.DeclaredMethod\(typeof\(([^)]+)\),\s*"([^"]+)"([^)]*)\)')
    $auditedVerified = 0
    foreach ($entry in $auditedMatches) {
        $typeName = $entry.Groups[2].Value
        $methodName = $entry.Groups[3].Value
        $argsTail = $entry.Groups[4].Value
        $factoryType = $native.GetType($typeName)
        Confirm-Anchor ($null -ne $factoryType) "audited buyer factory type $typeName"
        if ($argsTail -match 'Type\.EmptyTypes') {
            $null = Get-NativeMethod $factoryType $methodName -Signature ''
        } elseif ($argsTail -match 'typeof\(int\)') {
            $null = Get-NativeMethod $factoryType $methodName -Signature 'System.Int32'
        } else {
            $null = Get-NativeMethod $factoryType $methodName
        }
        $auditedVerified++
    }
    Confirm-Anchor ($auditedVerified -ge 90) "audited native buyer factory count ($auditedVerified)"

    Write-Output "Native anchors: transpiler and hook targets, sealed pricing ($($pricingPresent.Count) optional methods), sealed fallback, $auditedVerified audited buyer factories, save grids, upgrade, tooltip and activation routes, printer ingredient cycle, $recyclerStatus"
} finally {
    $native.Dispose()
}
