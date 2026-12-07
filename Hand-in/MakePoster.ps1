# Renders Poster.html to Poster.png (1200 x 1800) with Microsoft Edge.
# Put your screenshots in Hand-in\Screenshots as shot1.png and shot2.png first.
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
$here = $PSScriptRoot
$profile = Join-Path $env:TEMP "poster-edge-profile"
Start-Process -Wait -FilePath $edge -ArgumentList "--headless=new", "--disable-gpu", "--hide-scrollbars",
    "--user-data-dir=$profile", "--window-size=1200,1800",
    "--screenshot=$here\Poster.png", "file:///$($here -replace '\\','/')/Poster.html"
Write-Host "Saved $here\Poster.png"
