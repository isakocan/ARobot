# PowerPoint ile PPTX -> PDF ve önizleme PNG.  pwsh pdf_yap.ps1 <pptx> <pdf> <png>
param($g, $c, $r)
$a = New-Object -ComObject PowerPoint.Application
try { $p = $a.Presentations.Open($g, -1, 0, 0); $p.SaveAs($c, 32); $p.Slides(1).Export($r, 'PNG', 1414, 2002); $p.Close() } finally { if ($a.Presentations.Count -eq 0) { $a.Quit() } }
