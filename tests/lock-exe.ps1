# Used by the Steam tests: locks the GOG exe's code the way Steam does, but with a made-up loader and key.
function Set-U32([byte[]]$b, [int]$at, [uint32]$v) { [BitConverter]::GetBytes($v).CopyTo($b, $at) }
function Lock-Exe([byte[]]$b) {
    $pe = [BitConverter]::ToInt32($b, 0x3C)
    $count = [BitConverter]::ToUInt16($b, $pe + 6); $opt = $pe + 24
    $entry = [BitConverter]::ToUInt32($b, $opt + 16)
    # the code (file offsets equal addresses in this exe)
    for ($i = 0x1000; $i -lt 0x228000; $i++) { $b[$i] = $b[$i] -bxor 0x5A }
    $imports = @{ VirtualProtect = 0; GetVersionExA = 0 }
    for ($d = [BitConverter]::ToInt32($b, $opt + 104); ($dll = [BitConverter]::ToInt32($b, $d + 12)); $d += 20) {
        $names = [BitConverter]::ToInt32($b, $d); $iat = [BitConverter]::ToInt32($b, $d + 16)
        for ($i = 0; ($n = [BitConverter]::ToInt32($b, $names + $i)); $i += 4) {
            if ($n -lt 0) { continue }
            $end = [Array]::IndexOf($b, [byte]0, $n + 2)
            $name = [Text.Encoding]::ASCII.GetString($b, $n + 2, $end - $n - 2)
            if ($imports.ContainsKey($name)) { $imports[$name] = 0x400000 + $iat + $i }
        }
    }
    $code = [Collections.Generic.List[byte]]::new()
    function Add-Code([byte[]]$x) { $code.AddRange($x) }
    $data = 0x8E5800                                                                        # room for data in the section
    Add-Code (0xC7, 0x05); Add-Code ([BitConverter]::GetBytes($data + 16)); Add-Code ([BitConverter]::GetBytes(0x94))   # info.size
    Add-Code 0x68; Add-Code ([BitConverter]::GetBytes($data + 16)); Add-Code (0xFF, 0x15); Add-Code ([BitConverter]::GetBytes($imports.GetVersionExA))
    Add-Code 0x68; Add-Code ([BitConverter]::GetBytes($data)); Add-Code (0x6A, 0x40); Add-Code (0x68, 0, 0x70, 0x22, 0)
    Add-Code (0x68, 0, 0x10, 0x40, 0); Add-Code (0xFF, 0x15); Add-Code ([BitConverter]::GetBytes($imports.VirtualProtect))
    Add-Code (0xBE, 0, 0x10, 0x40, 0, 0xB9, 0, 0x70, 0x22, 0, 0x80, 0x36, 0x5A, 0x46, 0xE2, 0xFA)   # unlock: xor [esi],5A; inc esi; loop
    Add-Code 0x68; Add-Code ([BitConverter]::GetBytes([uint32](0x400000 + $entry))); Add-Code 0xC3  # go to the game's start
    $section = New-Object byte[] 0x56000
    $code.ToArray().CopyTo($section, 0x2ED)
    $s = $opt + [BitConverter]::ToUInt16($b, $pe + 20) + 40 * $count
    [Text.Encoding]::ASCII.GetBytes('.bind').CopyTo($b, $s)
    Set-U32 $b ($s + 8) 0x56000; Set-U32 $b ($s + 12) 0x4E5000; Set-U32 $b ($s + 16) 0x56000; Set-U32 $b ($s + 20) $b.Length; Set-U32 $b ($s + 36) ([uint32]3758096480)
    [BitConverter]::GetBytes([uint16]($count + 1)).CopyTo($b, $pe + 6)
    Set-U32 $b ($opt + 16) 0x4E52ED; Set-U32 $b ($opt + 56) 0x53B000
    , ($b + $section)
}
