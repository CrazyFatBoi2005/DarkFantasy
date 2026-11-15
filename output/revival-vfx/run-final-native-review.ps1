param([ValidateSet('Tests','Lab','Farm')][string[]]$Modes=@('Tests','Lab','Farm'))
$ErrorActionPreference='Stop'
$taskRoot='C:/Users/zakor/.codex/worktrees/e767/Dark fantasy'
$editor='C:/Program Files/Unity/Hub/Editor/6000.5.10f1/Editor/Unity.exe'
foreach($mode in $modes){
    $started=Get-Date
    $log=Join-Path $taskRoot ('output/revival-vfx/unity-'+$mode.ToLowerInvariant()+'-final.log')
    $arguments=@('-batchmode','-force-d3d11','-job-worker-count','2','-screen-width','1280','-screen-height','720','-projectPath',('"'+$taskRoot+'"'),'-logFile',('"'+$log+'"'))
    if($mode -eq 'Tests'){
        $arguments+=@('-runTests','-testPlatform','EditMode','-testFilter','DarkFantasy.EditorTests.HoldActionTests;DarkFantasy.EditorTests.SkeletonAssemblyTests;DarkFantasy.EditorTests.FarmPartyCheckpointTests;DarkFantasy.EditorTests.FranksConveyorTests','-testResults',('"'+(Join-Path $taskRoot 'output/revival-vfx/editmode-tests.xml')+'"'))
    }else{$arguments+=@('-executeMethod',('DarkFantasy.EditorTools.RevivalTaskReview.Run'+$mode))}
    $run=Start-Process -FilePath $editor -ArgumentList $arguments -PassThru -WindowStyle Hidden
    Write-Output ($mode+' native PID '+$run.Id)
    while(-not $run.HasExited){Start-Sleep -Seconds 5; $run.Refresh(); if(((Get-Date)-$started).TotalMinutes -gt 30){throw ($mode+' exceeded 30 minutes; inspect '+$log)}}
    if($run.ExitCode -ne 0){throw ($mode+' failed with exit '+$run.ExitCode+'; inspect '+$log)}
    if($mode -eq 'Tests'){
        $proof=Join-Path $taskRoot 'output/revival-vfx/editmode-tests.xml'
        if((Get-Item -LiteralPath $proof).LastWriteTime -lt $started){throw 'Stale native test report'}
        [xml]$report=Get-Content -LiteralPath $proof -Raw
        $result=$report.'test-run'
        if([int]$result.total -le 0 -or [int]$result.failed -ne 0 -or $result.result -ne 'Passed'){throw 'Native EditMode tests did not pass'}
        Write-Output ('Native EditMode passed: '+$result.passed+'/'+$result.total)
    }else{
        $proof=Join-Path $taskRoot ('output/revival-vfx/'+$mode.ToLowerInvariant()+'-result.txt')
        if(-not (Test-Path -LiteralPath $proof) -or (Get-Item -LiteralPath $proof).LastWriteTime -lt $started){throw ($mode+' has no fresh PASS result')}
        Write-Output ($mode+' native review passed')
    }
}
Write-Output 'NATIVE_REVIVAL_FINAL_REVIEW_COMPLETE'
