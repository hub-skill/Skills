# Roda os testes e falha se alguma linha da API ficar sem cobertura (piso de 100%, como no Python).
# Soma os relatorios dos dois projetos de teste. Uso, na raiz da solucao:
#   powershell -ExecutionPolicy Bypass -File verificar-cobertura.ps1     (no Linux/CI: pwsh verificar-cobertura.ps1)
param([string]$Resultados = (Join-Path $PSScriptRoot 'cobertura'))

if (Test-Path $Resultados) { Remove-Item $Resultados -Recurse -Force }
dotnet test (Resolve-Path $PSScriptRoot).Path --collect:"XPlat Code Coverage" --results-directory $Resultados
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$barra = [string][char]92   # barra invertida
$linhas = @{}
foreach ($relatorio in Get-ChildItem $Resultados -Recurse -Filter coverage.cobertura.xml) {
    [xml]$xml = Get-Content $relatorio.FullName -Raw
    foreach ($classe in $xml.SelectNodes('//class')) {
        $arquivo = $classe.filename.Replace($barra, '/')
        if ($arquivo -match '(^|/)obj/' -or $arquivo -like '*.g.cs') { continue }
        $arquivo = $arquivo -replace '^.*/src/', ''
        foreach ($linha in $classe.SelectNodes('.//line')) {
            $chave = "$($arquivo):$($linha.number)"
            $linhas[$chave] = [long]$linhas[$chave] + [long]$linha.hits
        }
    }
}

if ($linhas.Count -eq 0) { Write-Host 'Nenhum relatorio de cobertura encontrado.'; exit 1 }
$faltam = @($linhas.Keys | Where-Object { $linhas[$_] -eq 0 } | Sort-Object)
$cobertura = 100 * ($linhas.Count - $faltam.Count) / $linhas.Count
Write-Host ('Cobertura de linhas: {0:N1}% ({1} de {2})' -f $cobertura, ($linhas.Count - $faltam.Count), $linhas.Count)
if ($faltam.Count -gt 0) {
    Write-Host 'Linhas sem cobertura:'
    $faltam | ForEach-Object { Write-Host "  $_" }
    exit 1
}
