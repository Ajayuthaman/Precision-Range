<#
.SYNOPSIS
    Sends commands to Precision Range's UDP listener and prints its replies.

.DESCRIPTION
    Messages use the format PR1;COMMAND or PR1;NOTE;text. Commands: START, PAUSE, RESUME, END, PING, NOTE.
    The game must be running (in the Editor or the build). Ports and address come from network.json in
    %USERPROFILE%\AppData\LocalLow\Ajay\Precision Range (defaults: 127.0.0.1, ports 5005, 5006 and 5007).

.EXAMPLE
    .\Send-UdpMessage.ps1 -Message "PR1;PING"
    Sends one PING to port 5005 and prints the reply.

.EXAMPLE
    .\Send-UdpMessage.ps1 -Message "PR1;NOTE;wind picking up" -Port 5007

.EXAMPLE
    .\Send-UdpMessage.ps1 -Demo
    Runs a short scripted session across all three ports: ping, start, note, pause, resume, a malformed
    message, and end.

.EXAMPLE
    .\Send-UdpMessage.ps1 -Interactive
    Type commands one at a time: start, pause, resume, end, ping, note <text>, port <number>, or any raw
    PR1 message. Type quit to stop.

.EXAMPLE
    .\Send-UdpMessage.ps1 -Flood 3000
    Sends 3000 PINGs spread over all ports as fast as possible, to show the game keeps running (press F2
    in the game to watch the counters and frame time).
#>
[CmdletBinding(DefaultParameterSetName = 'Single')]
param(
    [Parameter(ParameterSetName = 'Single', Position = 0)]
    [string] $Message = 'PR1;PING',

    [Parameter(ParameterSetName = 'Single')]
    [Parameter(ParameterSetName = 'Interactive')]
    [int] $Port = 5005,

    [Parameter(ParameterSetName = 'Demo', Mandatory = $true)]
    [switch] $Demo,

    [Parameter(ParameterSetName = 'Interactive', Mandatory = $true)]
    [switch] $Interactive,

    [Parameter(ParameterSetName = 'Flood', Mandatory = $true)]
    [ValidateRange(1, 100000)]
    [int] $Flood,

    [Parameter(ParameterSetName = 'Demo')]
    [Parameter(ParameterSetName = 'Flood')]
    [int[]] $Ports = @(5005, 5006, 5007),

    [string] $Address = '127.0.0.1',

    [ValidateRange(0, 10000)]
    [int] $TimeoutMs = 1000
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$client = New-Object System.Net.Sockets.UdpClient
$client.Client.ReceiveTimeout = [Math]::Max($TimeoutMs, 1)
$encoding = New-Object System.Text.UTF8Encoding($false)

function Send-One([string] $Text, [int] $TargetPort, [bool] $WaitForReply = $true) {
    $bytes = $encoding.GetBytes($Text)
    [void] $client.Send($bytes, $bytes.Length, $Address, $TargetPort)
    if (-not $WaitForReply -or $TimeoutMs -eq 0) {
        return
    }

    $remote = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
    try {
        $reply = $encoding.GetString($client.Receive([ref] $remote))
        $colour = if ($reply.StartsWith('PR1;OK')) { 'Green' } else { 'Yellow' }
        Write-Host ("{0,-5} -> {1,-30} {2}" -f $TargetPort, $Text, $reply) -ForegroundColor $colour
    }
    catch {
        Write-Host ("{0,-5} -> {1,-30} no reply (is the game running and listening on this port?)" -f $TargetPort, $Text) -ForegroundColor Red
    }
}

try {
    switch ($PSCmdlet.ParameterSetName) {
        'Single' {
            Send-One $Message $Port
        }

        'Demo' {
            $steps = @(
                @{ Text = 'PR1;PING';                    Port = $Ports[0]; Pause = 0.5 },
                @{ Text = 'PR1;START';                   Port = $Ports[1 % $Ports.Count]; Pause = 3 },
                @{ Text = 'PR1;NOTE;wind picking up';    Port = $Ports[2 % $Ports.Count]; Pause = 2 },
                @{ Text = 'PR1;PAUSE';                   Port = $Ports[0]; Pause = 2 },
                @{ Text = 'PR1;PING';                    Port = $Ports[1 % $Ports.Count]; Pause = 0.5 },
                @{ Text = 'PR1;RESUME';                  Port = $Ports[2 % $Ports.Count]; Pause = 2 },
                @{ Text = 'HELLO';                       Port = $Ports[0]; Pause = 0.5 },
                @{ Text = 'PR1;FIRE';                    Port = $Ports[1 % $Ports.Count]; Pause = 0.5 },
                @{ Text = 'PR1;END';                     Port = $Ports[2 % $Ports.Count]; Pause = 0 }
            )
            foreach ($step in $steps) {
                Send-One $step.Text $step.Port
                Start-Sleep -Milliseconds ([int] ($step.Pause * 1000))
            }
        }

        'Interactive' {
            Write-Host "Sending to $Address port $Port. Commands: start, pause, resume, end, ping, note <text>, port <number>, quit."
            while ($true) {
                $line = Read-Host ("[{0}]" -f $Port)
                if ($null -eq $line) {
                    break
                }

                $line = $line.Trim()
                if ($line -eq '') {
                    continue
                }

                $words = $line -split '\s+', 2
                $command = $words[0].ToLowerInvariant()
                if ($command -eq 'quit' -or $command -eq 'exit') {
                    break
                }

                if ($command -eq 'port') {
                    $newPort = 0
                    if ($words.Count -eq 2 -and [int]::TryParse($words[1], [ref] $newPort) -and $newPort -ge 1 -and $newPort -le 65535) {
                        $Port = $newPort
                    }
                    else {
                        Write-Host 'Usage: port <number>, for example port 5006' -ForegroundColor Yellow
                    }

                    continue
                }

                $text = switch ($command) {
                    'note' { if ($words.Count -eq 2) { "PR1;NOTE;$($words[1])" } else { 'PR1;NOTE' } }
                    { $_ -in 'start', 'pause', 'resume', 'end', 'ping' } { "PR1;$($command.ToUpperInvariant())" }
                    default { $line }
                }

                Send-One $text $Port
            }
        }

        'Flood' {
            $timer = [System.Diagnostics.Stopwatch]::StartNew()
            for ($i = 0; $i -lt $Flood; $i++) {
                Send-One 'PR1;PING' $Ports[$i % $Ports.Count] $false
            }
            $timer.Stop()
            Write-Host ("Sent {0} messages to ports {1} in {2:0.00} s." -f $Flood, ($Ports -join ', '), $timer.Elapsed.TotalSeconds)
            Write-Host 'Replies were not awaited. Press F2 in the game to see the counts and frame time.'
        }
    }
}
finally {
    $client.Close()
}
