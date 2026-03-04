$files = Get-ChildItem -Path "d:\Downloads\CarWashDb\CarWashDb\Views" -Filter "*.cshtml" -Recurse

foreach ($file in $files) {
    # Skip Layout as it has sidebar icons, not button icons
    if ($file.FullName -match "_Layout.cshtml") {
        continue
    }

    $lines = Get-Content $file.FullName
    $changed = $false
    
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        
        # Check if line has a bootstrap icon
        if ($line -match '<i\s+class="bi[^"]*"\s*><\/i>') {
            
            # Check if this line or surrounding lines (like -1 to +2) have "btn" or "button"
            $hasButton = $false
            if ($line -match 'btn' -or $line -match '<button' -or $line -match '</button>') {
                $hasButton = $true
            } elseif ($i -gt 0 -and ($lines[$i-1] -match 'btn' -or $lines[$i-1] -match '<button')) {
                $hasButton = $true
            } elseif ($i -gt 1 -and ($lines[$i-2] -match 'btn' -or $lines[$i-2] -match '<button')) {
                $hasButton = $true
            } elseif ($i -lt ($lines.Count - 1) -and ($lines[$i+1] -match 'btn' -or $lines[$i+1] -match '</button>')) {
                $hasButton = $true
            } elseif ($i -lt ($lines.Count - 2) -and ($lines[$i+2] -match 'btn' -or $lines[$i+2] -match '</button>')) {
                $hasButton = $true
            }
            
            if ($hasButton) {
                # Remove the icon and its surrounding spaces intelligently
                $newLine = [regex]::Replace($line, '\s*<i\s+class="bi[^"]*"\s*><\/i>\s*', ' ')
                # Trim if it's just spaces now, but we want to retain indent if possible. 
                # The above regex might swallow leading spaces, let's just do a simpler replace:
                $newLine = [regex]::Replace($line, '<i\s+class="bi[^"]*"\s*><\/i>\s*', '')
                
                # If there's just whitespace left, clear it
                if ([string]::IsNullOrWhiteSpace($newLine)) {
                    $newLine = ""
                }
                
                if ($line -cne $newLine) {
                    $lines[$i] = $newLine
                    $changed = $true
                }
            }
        }
    }
    
    if ($changed) {
        Write-Host "Updated $($file.Name)"
        Set-Content -Path $file.FullName -Value $lines
    }
}
