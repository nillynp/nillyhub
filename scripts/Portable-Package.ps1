function Assert-NillyPortablePackage {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Repo,
        [Parameter(Mandatory = $true)][string]$Launcher
    )

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        if ($zip.Entries.Count -lt 1 -or $zip.Entries.Count -gt 4096) {
            throw 'The portable ZIP contains an unexpected number of entries.'
        }

        # Match NillyHub: accept a flat package or remove one shared wrapper directory.
        $prefix = $null
        foreach ($entry in $zip.Entries) {
            $raw = $entry.FullName.Replace('\', '/')
            $slash = $raw.IndexOf('/')
            if ($slash -le 0) { $prefix = $null; break }
            $first = $raw.Substring(0, $slash + 1)
            if ($null -eq $prefix) { $prefix = $first }
            elseif ($prefix -ine $first) { $prefix = $null; break }
        }

        $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        $expanded = 0L
        foreach ($entry in $zip.Entries) {
            $raw = $entry.FullName.Replace('\', '/')
            $name = $raw.TrimEnd('/')
            if (-not $name -or $name -match '[\x00-\x1f:<>"|?*]') {
                throw "Invalid portable ZIP entry: $raw"
            }
            foreach ($part in $name.Split('/')) {
                if (-not $part -or $part.EndsWith('.') -or $part.EndsWith(' ')) {
                    throw "Invalid portable ZIP entry: $raw"
                }
            }
            if ($raw.EndsWith('/')) { continue }
            if ($null -ne $prefix) { $name = $raw.Substring($prefix.Length) }
            if (-not $names.Add($name)) { throw "Duplicate portable ZIP entry: $name" }
            $expanded += $entry.Length
            if ($expanded -gt 128MB) { throw 'The unpacked package exceeds 128 MB.' }
            if ($Repo -eq 'nillyshell-ai-downloads' -and $name.EndsWith('.cs', [StringComparison]::OrdinalIgnoreCase)) {
                throw 'NillyShell AI public ZIP must not contain application source.'
            }
            if ($name -match '\.(vbs|bat|cmd)$') {
                $s = $entry.Open()
                try {
                    $hdr = New-Object byte[] 3
                    $read = $s.Read($hdr, 0, 3)
                    if ($read -eq 3 -and $hdr[0] -eq 0xEF -and $hdr[1] -eq 0xBB -and $hdr[2] -eq 0xBF) {
                        throw "Portable ZIP contains UTF-8 BOM in WSH/batch script (causes WSH 800A0408): $name"
                    }
                } finally { $s.Dispose() }
            }
        }

        $installer = 'Install_' + [IO.Path]::GetFileNameWithoutExtension($Launcher) + '.ps1'
        $required = switch ($Repo) {
            'nillyhub' { $installer; 'desktop/NillyHub.cs' }
            'nilly-pc-manager-tools' { $Launcher; 'PCManagerLite.ps1' }
            'nillyshell-ai-downloads' { $installer; $Launcher }
            default { $installer }
        }
        foreach ($name in $required) {
            if (-not $names.Contains($name)) { throw "Portable ZIP is missing $name." }
            $expected = $prefix + $name
            $entry = $zip.Entries | Where-Object { $_.FullName.Replace('\', '/') -ieq $expected } | Select-Object -First 1
            if ($entry.Length -eq 0) { throw "Required file is empty: $name." }
        }
    } finally {
        $zip.Dispose()
    }
}
