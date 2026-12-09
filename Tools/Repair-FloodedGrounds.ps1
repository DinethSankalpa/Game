# Run after importing Flooded Grounds into Unity 6.6.
$root = Join-Path $PSScriptRoot '../Assets/Flooded_Grounds/PostProcessing/Editor'
function Update-Source($relative, $replace) {
    $file = (Resolve-Path (Join-Path $root $relative)).Path
    $original = [IO.File]::ReadAllText($file)
    $updated = & $replace $original
    if ($updated -cne $original) { [IO.File]::WriteAllText($file, $updated) }
}
Update-Source 'PropertyDrawers/MinDrawer.cs' { param($s)
    $s.Replace('using UnityEngine.PostProcessing;', 'using MinAttribute = UnityEngine.PostProcessing.MinAttribute;')
}
Update-Source 'Utils/CurveEditor.cs' { param($s)
    $s.Replace('EventType.repaint','EventType.Repaint').Replace('EventType.mouseDown','EventType.MouseDown').Replace('EventType.keyDown','EventType.KeyDown')
}
Update-Source 'PostProcessingFactory.cs' { param($s)
    if (!$s.Contains('class DoCreatePostProcessingProfile : EndNameEditAction')) { return $s }
    $s = $s.Substring(0,$s.IndexOf('    class DoCreatePostProcessingProfile')) + "}`n"
    $start = $s.IndexOf('            var icon')
    $end = $s.IndexOf('        }',$start)
    $s.Substring(0,$start) + "            var profile = ScriptableObject.CreateInstance<PostProcessingProfile>();`n            profile.fog.enabled = true;`n            ProjectWindowUtil.CreateAsset(profile, `"New Post-Processing Profile.asset`");`n" + $s.Substring($end)
}
