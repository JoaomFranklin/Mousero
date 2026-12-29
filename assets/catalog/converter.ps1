# Junta a pesquisa ao catálogo: lê *.json de -Pesquisa, confere item por item e regrava catalog.seed.json.
# Os itens que não são kind "macro" ficam como estão, letra por letra. Compile antes: quem confere é o Catalog.Read do próprio Mousero.exe.
#   powershell -ExecutionPolicy Bypass -File converter.ps1 -Pesquisa C:\pasta [-SoConferir]
param([Parameter(Mandatory = $true)][string]$Pesquisa, [string]$Exe, [string]$Seed, [switch]$SoConferir)
$ErrorActionPreference = 'Stop'
if (-not $Exe) { $Exe = Join-Path $PSScriptRoot '..\..\Mousero.exe' }
if (-not $Seed) { $Seed = Join-Path $PSScriptRoot 'catalog.seed.json' }
Add-Type -AssemblyName System.Web.Extensions
$json = New-Object System.Web.Script.Serialization.JavaScriptSerializer; $json.MaxJsonLength = 50MB
$programa = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path $Exe)))
$estatico = [Reflection.BindingFlags]'Static,Public,NonPublic'
$ler = $programa.GetType('Catalog').GetMethod('Read', $estatico)
$minimo = $programa.GetType('Catalog').GetField('MacroEngine', $estatico).GetValue($null).ToString()

function Novo-Mapa { New-Object 'System.Collections.Generic.Dictionary[string,object]' }
function Texto($mapa, $campo) { if ($mapa.ContainsKey($campo) -and $null -ne $mapa[$campo]) { ([string]$mapa[$campo]).Trim() } else { '' } }
# o conversor do .NET não aceita os objetos embrulhados do PowerShell
function Escrever($o) {
    if ($null -eq $o) { 'null' }
    elseif ($o -is [bool]) { if ($o) { 'true' } else { 'false' } }
    elseif ($o -is [string]) { $json.Serialize([string]$o) }
    elseif ($o -is [Collections.IDictionary]) { '{' + (@(foreach ($k in $o.Keys) { $json.Serialize([string]$k) + ':' + (Escrever $o[$k]) }) -join ',') + '}' }
    elseif ($o -is [Collections.IEnumerable]) { '[' + (@(foreach ($x in $o) { Escrever $x }) -join ',') + ']' }
    else { [Convert]::ToString($o, [Globalization.CultureInfo]::InvariantCulture) }
}

function Converter-Item($item) {
    $fontes = @($item['fontes'] | Where-Object { $_ })
    if ($fontes.Count -eq 0) { throw 'sem fonte' }
    foreach ($campo in 'id', 'nome', 'alvo', 'paraQueServe', 'quandoUsar', 'oQueNaoFaz', 'requisitos', 'naoTestado') { if ((Texto $item $campo) -eq '') { throw "falta $campo" } }
    if ((Texto $item 'nome').Length -gt 45) { throw 'nome com mais de 45 letras' }
    # "Minecraft (mundo próprio)": o que está entre parênteses vai para a versão; o programa separa os dois por ": "
    $alvo = (Texto $item 'alvo').Replace(':', ''); $versao = Texto $item 'versaoOuData'
    if ($alvo -match '^(.+?) \((.+)\)$') { $alvo = $Matches[1]; $versao = $Matches[2] + ', ' + $versao }
    if ($alvo.Length -gt 40) { throw 'alvo com mais de 40 letras' }
    if ($alvo -match '^(Point ?Blank|PB)') { throw 'a Zepetto proíbe macros' }
    $tipo = @{ jogo = 'game'; programa = 'program'; plataforma = 'platform' }[(Texto $item 'tipoDeAlvo')]
    if (-not $tipo) { throw 'tipoDeAlvo desconhecido' }
    if ((Texto $item 'id').StartsWith('acesso-')) { $tipo = 'access' }
    # jogo conta como online, a menos que a pesquisa declare no resumo da regra que o item é só para um jogador
    $online = $tipo -eq 'game' -and -not ($item['regras'] -and (Texto $item['regras'] 'resumo') -like '*só para jogo de uma pessoa*')
    $lidos = @($fontes | ForEach-Object { Texto $_ 'lidoEm' } | Sort-Object)

    $sobre = Novo-Mapa
    $sobre['for'] = $tipo; $sobre['online'] = $online; $sobre['when'] = Texto $item 'quandoUsar'; $sobre['not'] = Texto $item 'oQueNaoFaz'
    $sobre['needs'] = Texto $item 'requisitos'; $sobre['untested'] = Texto $item 'naoTestado'; $sobre['process'] = Texto $item 'programaWindows'
    $regra = $item['regras']; $veredito = if ($regra) { Texto $regra 'veredito' } else { '' }
    if ($veredito -eq 'proibido') { throw 'a regra proíbe macros' }
    if ($online -and $veredito -notlike 'permitido*') { throw 'jogo online sem regra que permita' }
    if ($regra -and (Texto $regra 'url') -ne '' -and ($veredito -like 'permitido*' -or $tipo -in 'game', 'platform')) {
        $url = Texto $regra 'url'; $lido = Texto $regra 'lidoEm'
        if ($lido -eq '') { $lido = @($fontes | Where-Object { (Texto $_ 'url') -eq $url } | ForEach-Object { Texto $_ 'lidoEm' })[0] }
        if (-not $lido) { throw 'falta a data em que a regra foi lida' }
        $r = Novo-Mapa; $r['verdict'] = $veredito; $r['text'] = Texto $regra 'resumo'; $r['url'] = $url; $r['read'] = $lido
        $sobre['rule'] = $r
    } elseif ($veredito -like 'permitido*') { throw 'a regra não tem endereço' }
    $sobre['sources'] = @($fontes | ForEach-Object { $f = Novo-Mapa; $f['url'] = Texto $_ 'url'; $f['proves'] = Texto $_ 'oQueProva'; $f['read'] = Texto $_ 'lidoEm'; $f })

    $novo = Novo-Mapa
    $novo['schema'] = 1; $novo['id'] = Texto $item 'id'; $novo['version'] = '1.0.0'; $novo['name'] = Texto $item 'nome'; $novo['kind'] = 'macro'; $novo['class'] = 'any'; $novo['weapons'] = @('*')
    $novo['requiresCalibration'] = $false; $novo['confidence'] = Texto $item 'confianca'; $novo['hotkeyHint'] = Texto $item['macro'] 'Ligar'
    $novo['mechanism'] = Texto $item 'paraQueServe'; $novo['params'] = $item['macro']; $novo['about'] = $sobre; $novo['notes'] = Texto $item 'nomeNaComunidade' # só para a busca
    $novo['minEngine'] = $minimo; $novo['gameBuild'] = $alvo + ': ' + $versao; $novo['verifiedAt'] = $lidos[-1]
    $novo['author'] = 'mousero'; $novo['license'] = 'CC0-1.0'
    $mudanca = Novo-Mapa; $mudanca['v'] = '1.0.0'; $mudanca['d'] = 'versao inicial'; $novo['changelog'] = @($mudanca)
    # ida e volta: o texto que vai para o arquivo é o que o programa confere
    $linha = [string](Escrever $novo)
    $erros = New-Object 'System.Collections.Generic.List[string]'
    $argumentos = [object[]]::new(3); $argumentos[0] = $json.DeserializeObject($linha); $argumentos[1] = $false; $argumentos[2] = $erros.PSObject.BaseObject
    if ($null -eq $ler.Invoke($null, $argumentos)) { throw ($erros -join '; ') }
    $linha
}

$texto = [IO.File]::ReadAllText($Seed)
$antigos = @($texto -split "`r?`n" | Where-Object { $_.StartsWith('{"schema":1,"id":') -and -not $_.Contains('"kind":"macro"') } | ForEach-Object { $_.TrimEnd(',') })
$vistos = @{}; foreach ($linha in $antigos) { $vistos[$json.DeserializeObject($linha)['id']] = 'catálogo' }
$novos = @(); $recusados = 0
foreach ($arquivo in Get-ChildItem $Pesquisa -Filter *.json | Sort-Object Name) {
    foreach ($item in @($json.DeserializeObject([IO.File]::ReadAllText($arquivo.FullName)))) {
        try {
            $id = Texto $item 'id'
            if ($vistos.ContainsKey($id)) { throw "id repetido em $($vistos[$id])" }
            $novos += Converter-Item $item
            $vistos[$id] = $arquivo.Name
        } catch { $recusados++; "RECUSADO $($arquivo.Name) ${id}: $($_.Exception.Message)" }
    }
}
"$($antigos.Count) itens mantidos, $($novos.Count) novos, $recusados recusados"
if (-not $SoConferir) {
    $data = (Get-Date).ToString('yyyy-MM-dd')
    [IO.File]::WriteAllText($Seed, "{`"schema`":1,`"generatedAt`":`"$data`",`"channel`":`"seed`",`"entries`":[`n" + (($antigos + $novos) -join ",`n") + "`n]}`n", (New-Object Text.UTF8Encoding $false))
}
