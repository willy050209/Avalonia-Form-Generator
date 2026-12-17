param(
    [string[]]$Projects = @(
        "tests\AFG.Core.Tests\AFG.Core.Tests.csproj",
        "tests\AFG.Generators.Tests\AFG.Generators.Tests.csproj",
        "tests\AFG.UI.Tests\AFG.UI.Tests.csproj"
    ),
    [string]$Filter = "",
    [double]$Threshold = 95.0,
    [string]$OutputDir = "",
    [int]$TopUncovered = 15,
    [switch]$NoBuild,
    [switch]$SkipGate
)

$ErrorActionPreference = "Stop"
$rootDir = Split-Path -Parent $PSScriptRoot
Push-Location $rootDir

try {
    if ([string]::IsNullOrWhiteSpace($OutputDir)) {
        $OutputDir = Join-Path $env:TEMP "AFG_Coverage"
    }

    if (Test-Path $OutputDir) {
        Remove-Item $OutputDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

    $settingsPath = Join-Path $rootDir "coverlet.runsettings"

    foreach ($proj in $Projects) {
        Write-Host "=== Running coverage tests: $proj ===" -ForegroundColor Cyan
        $argsList = @(
            "test", $proj,
            "-c", "Debug",
            "--settings", $settingsPath,
            "--collect:XPlat Code Coverage",
            "--results-directory", $OutputDir
        )
        if ($NoBuild) {
            $argsList += "--no-build"
        }
        if (-not [string]::IsNullOrWhiteSpace($Filter)) {
            $argsList += @("--filter", $Filter)
        }

        & dotnet.exe @argsList
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Test execution failed for $proj (exit code $LASTEXITCODE)."
            exit $LASTEXITCODE
        }
    }

    $xmlFiles = Get-ChildItem -Path $OutputDir -Filter "coverage.cobertura.xml" -Recurse
    if (-not $xmlFiles -or $xmlFiles.Count -eq 0) {
        Write-Error "No coverage.cobertura.xml files were generated in $OutputDir."
        exit 1
    }

    $pkgLines = @{}
    $pkgBranches = @{}
    $fileUncovLines = @{}
    $fileUncovBranches = @{}

    foreach ($xmlFile in $xmlFiles) {
        [xml]$doc = Get-Content $xmlFile.FullName
        foreach ($pkg in $doc.coverage.packages.package) {
            $pName = $pkg.name
            if (-not $pkgLines.ContainsKey($pName)) {
                $pkgLines[$pName] = @{}
                $pkgBranches[$pName] = @{}
                $fileUncovLines[$pName] = @{}
                $fileUncovBranches[$pName] = @{}
            }

            foreach ($cls in $pkg.classes.class) {
                $clsName = $cls.name
                $fileName = $cls.filename
                if (-not $cls.lines -or -not $cls.lines.line) { continue }

                foreach ($ln in $cls.lines.line) {
                    if (-not $ln) { continue }
                    $num = [int]$ln.number
                    $hits = [int]$ln.hits
                    $key = "$clsName|$fileName|$num"

                    if (-not $pkgLines[$pName].ContainsKey($key) -or $hits -gt $pkgLines[$pName][$key].Hits) {
                        $pkgLines[$pName][$key] = [pscustomobject]@{ File = $fileName; Line = $num; Hits = $hits }
                    }

                    if ($ln.branch -eq "True" -and $ln.'condition-coverage' -match '\((\d+)/(\d+)\)') {
                        $bc = [int]$Matches[1]
                        $bt = [int]$Matches[2]
                        if (-not $pkgBranches[$pName].ContainsKey($key) -or $bc -gt $pkgBranches[$pName][$key].Cov) {
                            $pkgBranches[$pName][$key] = [pscustomobject]@{ File = $fileName; Line = $num; Cov = $bc; Tot = $bt }
                        }
                    }
                }
            }
        }
    }

    Write-Host "`n=== Merged Coverage Summary ===" -ForegroundColor Green
    $allTargets = @("AFG.Core", "AFG.Generators", "AFG.Shared", "AFG.Desktop")
    $totalLC = 0; $totalLT = 0; $totalBC = 0; $totalBT = 0
    $failedTargets = @()

    foreach ($pName in ($pkgLines.Keys | Sort-Object)) {
        $lines = $pkgLines[$pName].Values
        $lt = $lines.Count
        $lc = ($lines | Where-Object { $_.Hits -gt 0 }).Count

        $branches = $pkgBranches[$pName].Values
        $bc = 0; $bt = 0
        foreach ($b in $branches) { $bc += $b.Cov; $bt += $b.Tot }

        $totalLC += $lc; $totalLT += $lt
        $totalBC += $bc; $totalBT += $bt

        $lPct = if ($lt -gt 0) { [math]::Round($lc * 100.0 / $lt, 2) } else { 100.0 }
        $bPct = if ($bt -gt 0) { [math]::Round($bc * 100.0 / $bt, 2) } else { 100.0 }

        $color = if ($lPct -ge $Threshold -and $bPct -ge $Threshold) { "Green" } else { "Yellow" }
        Write-Host ("  {0,-16} Line: {1,5}/{2,5} ({3,6:N2}%) | Branch: {4,5}/{5,5} ({6,6:N2}%)" -f $pName, $lc, $lt, $lPct, $bc, $bt, $bPct) -ForegroundColor $color

        if ($allTargets -contains $pName -and ($lPct -lt $Threshold -or $bPct -lt $Threshold)) {
            $failedTargets += $pName
        }

        if ($TopUncovered -gt 0) {
            $byFile = @{}
            foreach ($entry in $lines) {
                if (-not $byFile.ContainsKey($entry.File)) {
                    $byFile[$entry.File] = [pscustomobject]@{ LC = 0; LT = 0; BC = 0; BT = 0; MissingLines = [System.Collections.Generic.List[int]]::new(); PartialBranchLines = [System.Collections.Generic.List[string]]::new() }
                }
                $fObj = $byFile[$entry.File]
                $fObj.LT++
                if ($entry.Hits -gt 0) { $fObj.LC++ } else { $fObj.MissingLines.Add($entry.Line) }
            }
            foreach ($bEntry in $branches) {
                $fObj = $byFile[$bEntry.File]
                $fObj.BC += $bEntry.Cov
                $fObj.BT += $bEntry.Tot
                if ($bEntry.Cov -lt $bEntry.Tot) {
                    $fObj.PartialBranchLines.Add("$($bEntry.Line)($($bEntry.Cov)/$($bEntry.Tot))")
                }
            }

            $fileRows = foreach ($fn in $byFile.Keys) {
                $o = $byFile[$fn]
                $uncovL = $o.LT - $o.LC
                $uncovB = $o.BT - $o.BC
                if ($uncovL -gt 0 -or $uncovB -gt 0) {
                    $fp = if ($o.LT -gt 0) { [math]::Round($o.LC * 100.0 / $o.LT, 1) } else { 100.0 }
                    $bp = if ($o.BT -gt 0) { [math]::Round($o.BC * 100.0 / $o.BT, 1) } else { 100.0 }
                    [pscustomobject]@{
                        File = $fn; LPct = $fp; LC = $o.LC; LT = $o.LT; UncovL = $uncovL
                        BPct = $bp; BC = $o.BC; BT = $o.BT; UncovB = $uncovB
                        SampleLines = ($o.MissingLines | Select-Object -Unique | Sort-Object | Select-Object -First 12) -join ","
                        SampleBranches = ($o.PartialBranchLines | Select-Object -Unique | Select-Object -First 8) -join ","
                    }
                }
            }

            $fileRows | Sort-Object @{Expression={ $_.UncovL + $_.UncovB }; Descending=$true} | Select-Object -First $TopUncovered | ForEach-Object {
                Write-Host ("    - L:{0,5:N1}%({1}/{2}) B:{3,5:N1}%({4}/{5}) [missL:{6} | missB:{7}] {8}" -f $_.LPct, $_.LC, $_.LT, $_.BPct, $_.BC, $_.BT, $_.SampleLines, $_.SampleBranches, $_.File) -ForegroundColor DarkGray
            }
        }
    }

    $tLPct = if ($totalLT -gt 0) { [math]::Round($totalLC * 100.0 / $totalLT, 2) } else { 100.0 }
    $tBPct = if ($totalBT -gt 0) { [math]::Round($totalBC * 100.0 / $totalBT, 2) } else { 100.0 }
    Write-Host ("  {0,-16} Line: {1,5}/{2,5} ({3,6:N2}%) | Branch: {4,5}/{5,5} ({6,6:N2}%)" -f "TOTAL", $totalLC, $totalLT, $tLPct, $totalBC, $totalBT, $tBPct) -ForegroundColor White

    $isFullRun = ($Projects.Count -eq 3 -and [string]::IsNullOrWhiteSpace($Filter) -and -not $SkipGate)
    if ($isFullRun) {
        foreach ($req in $allTargets) {
            if (-not $pkgLines.ContainsKey($req)) {
                $failedTargets += $req
            }
        }
        if ($failedTargets.Count -gt 0 -or $tLPct -lt $Threshold -or $tBPct -lt $Threshold) {
            Write-Host "`n[FAILED] Coverage threshold ($Threshold%) not met for: $($failedTargets -join ', ')" -ForegroundColor Red
            exit 1
        }
        Write-Host "`n[PASSED] All 4 assemblies and TOTAL meet >= $Threshold% Line & Branch coverage!" -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
