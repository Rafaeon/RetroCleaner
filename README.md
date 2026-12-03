<p align="center">
  <img src="src/RetroCleaner.App/Assets/retrocleaner-256.png" width="96" alt="RetroCleaner">
</p>

# RetroCleaner

CLI + GUI (WPF) de higiene e auditoria de sistema para Windows, nascido do [CLICleaner v1](https://github.com/Rafaeon/clicleaner).

## Stack

- **.NET 10** (WPF para a GUI, console para o CLI)
- **C#**, `net10.0` / `net10.0-windows`, `SupportedOSPlatform: windows`
- **xUnit** para testes, **GitHub Actions** para CI
- Core isolado (`RetroCleaner.Core`) — o mesmo assembly serve CLI e GUI, sem dependências NuGet externas

## Estrutura

```
src/RetroCleaner.Core/   # lógica de negócio (sem UI)
  Cleaning/              # limpeza (dry-run/apply + Lixeira)
  Disk/                  # analisador de espaço em disco
  Elevation/             # worker elevado sob demanda (UAC) + journal de progresso
  Residuals/             # canal 03: pastas órfãs, registro, serviços e tarefas
  Startup/               # canal 04: Run/RunOnce, pasta Startup, tarefas e Winlogon
  Support/               # helpers compartilhados (CSV do PowerShell)
  Targets/               # 12 alvos de limpeza (port do CLICleaner v1)
  Utilities/             # BytesFormatter etc.
src/RetroCleaner.Cli/    # interface de linha de comando
src/RetroCleaner.App/    # GUI WPF (4 canais: limpeza, disco, resíduos e startup)
  Assets/                # ícone do app (ICO 16–256 px) + preview 256
  Controls/              # SegmentBar (barra de progresso segmentada)
  Theme/                 # tema configurável + presets + theme.json
  ViewModels/            # CleanViewModel, DiskViewModel, ResidueViewModel, StartupViewModel
  Views/                 # CleanView, DiskView, ResidueView, StartupView, ConfirmDialog
scripts/                 # publish.ps1 (portáteis), build-installer.ps1 (Inno Setup), generate-icon.ps1
installer/               # RetroCleaner.iss (instalador Windows)
Directory.Build.props    # versão e metadados compartilhados dos assemblies
tests/RetroCleaner.Core.Tests/  # testes xUnit
```

## Rodar o CLI

```powershell
# Listar alvos
dotnet run --project src/RetroCleaner.Cli -- clean --list

# Dry-run (padrão — nada é apagado)
dotnet run --project src/RetroCleaner.Cli -- clean

# Aplicar de verdade (envia para a Lixeira, não exclui permanentemente)
dotnet run --project src/RetroCleaner.Cli -- clean --apply

# Análise de disco
dotnet run --project src/RetroCleaner.Cli -- disk --top 10

# Resíduos de software desinstalado (pastas, registro, serviços, tarefas)
dotnet run --project src/RetroCleaner.Cli -- residue
dotnet run --project src/RetroCleaner.Cli -- residue --only uninstall,services,tasks
dotnet run --project src/RetroCleaner.Cli -- residue --exclude folders

# Programas que iniciam com o Windows
dotnet run --project src/RetroCleaner.Cli -- startup
dotnet run --project src/RetroCleaner.Cli -- startup --only run,runonce
dotnet run --project src/RetroCleaner.Cli -- startup --exclude winlogon
```

## Rodar a GUI

```powershell
dotnet run --project src/RetroCleaner.App
```

A GUI tem nav lateral com 4 canais:

1. **01 Limpeza** — alvos de higiene, scan em background, cancelável, e limpeza para a Lixeira
2. **02 Espaço em disco** — resumo de uso, maiores pastas e arquivos > 200 MB
3. **03 Resíduos** — scan por categoria, resumo e lista de achados (somente leitura)
4. **04 Startup** — scan por origem, risco alto/médio/baixo, alvo, assinatura e origem (somente leitura)

A limpeza envia para a Lixeira em lotes de 256 itens usando `IFileOperation` (a API do Explorer). O progresso anda dentro do alvo e **CANCELAR** interrompe entre lotes, sem esperar o alvo terminar — inclusive durante a varredura. Nada é apagado permanentemente: se um item não puder ir para a Lixeira, ele fica no disco e aparece como erro no resultado.

Alvos que exigem administrador (Temp do Windows, Prefetch, Delivery Optimization, Windows Update e WER) pedem elevação **na hora**, sem reiniciar o app: o próprio executável é aberto como worker via UAC, limpa só esses alvos e devolve progresso/resultado pelo journal. Os alvos de usuário continuam no processo normal; se o UAC for cancelado, nada é alterado. Se o app já estiver elevado, tudo roda direto.

Confirmações (limpar e interromper uma limpeza ou varredura) usam um modal próprio do app, no mesmo estilo e tema — sem `MessageBox` nativo. `ENTER` confirma, `ESC` cancela, e o cabeçalho arrasta a janela.

O GUI, o CLI e o instalador usam o mesmo ícone próprio (quadrado escuro, moldura laranja e barras creme). A versão mostrada na barra lateral vem do assembly, não de um texto fixo.

### Tema

O visual é retro-futurista (estilo Teenage Engineering) e o tema é configurável: o botão **TEMA** cicla entre presets (TE Orange, Terminal Green, Amber CRT, Ice Blue) e grava em:

```
%APPDATA%\RetroCleaner\theme.json
```

O arquivo aceita qualquer cor hexadecimal e uma lista de fontes com fallback (`Departure Mono, JetBrains Mono, Cascadia Mono, Consolas`). Se o arquivo estiver ausente ou corrompido, o app volta ao preset TE Orange.

## Instalar

Baixe o instalador da versão mais recente em [Releases](https://github.com/Rafaeon/RetroCleaner/releases/latest):

- `RetroCleaner-<versão>-win-x64-setup.exe` — instala por usuário em `%LOCALAPPDATA%\Programs\RetroCleaner`, cria atalho no Menu Iniciar (e opcionalmente na área de trabalho) e registra a desinstalação em Configurações → Aplicativos.
- `RetroCleaner-<versão>-win-x64-portable.zip` — GUI + CLI + licença, sem instalação.

O instalador **não pede administrador**: a elevação acontece só quando um alvo administrativo é limpo. Também é possível escolher a instalação para todos os usuários no wizard (aí sim com UAC). O CLI fica em `%LOCALAPPDATA%\Programs\RetroCleaner\RetroCleaner.Cli.exe`.

O instalador ainda não é assinado digitalmente, então o SmartScreen pode exibir um aviso na primeira execução (**Mais informações → Executar assim mesmo**). Os checksums SHA-256 ficam na mesma release.

## Publicar (portátil)

Gera o executável self-contained (não exige .NET instalado na máquina de destino):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/publish.ps1
```

Saída:

```
publish/win-x64/app/RetroCleaner.App.exe   # GUI (single-file, ~59 MB)
publish/win-x64/cli/RetroCleaner.Cli.exe   # CLI (single-file, ~36 MB)
publish/win-x64/publish-info.txt           # versão, runtime, commit
```

Opções: `-Runtime win-arm64`, `-Version 0.4.0`, `-SkipTests`, `-KeepOld`, `-OutputRoot <pasta>`.
O script roda os testes antes do publish (use `-SkipTests` para pular).

### Instalador

Requer [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1
```

O script publica os binários e compila `installer/RetroCleaner.iss`:

```
publish/win-x64/installer/RetroCleaner-0.3.4-win-x64-setup.exe
publish/win-x64/installer/RetroCleaner-0.3.4-win-x64-setup.exe.sha256
```

Opções: `-Version 0.4.0`, `-SkipPublish` (reusa o publish existente), `-SkipTests`, `-Iscc <caminho>`.

## Release

O workflow `.github/workflows/release.yml` dispara em tags `v*` (ou manualmente em **Actions → Release → Run workflow**):

```powershell
git tag v0.3.4
git push origin v0.3.4
```

Ele roda os testes, publica o portátil, gera o instalador e o zip portátil, calcula SHA-256 e cria a release no GitHub com os três arquivos anexados (`setup.exe`, `portable.zip`, `.sha256`).

## Testes e CI

```powershell
dotnet test tests/RetroCleaner.Core.Tests/RetroCleaner.Core.Tests.csproj -c Release
```

CI roda em todo push/PR no `windows-latest` com .NET 10 (build + test). O workflow de release roda em tags `v*` e publica os binários no GitHub.

## Roadmap

- [x] Core de limpeza + análise de disco (port do CLICleaner v1)
- [x] CLI (`clean`, `disk`)
- [x] GUI WPF: shell navegável, tema configurável, canais 01 e 02
- [x] Core do canal 03 (Resíduos): pastas órfãs, entradas de desinstalação, serviços e tarefas agendadas
- [x] Core do canal 04 (Startup): Run/RunOnce, pasta Startup, tarefas de logon e Winlogon, com assinatura/risco
- [x] CLI `startup`
- [x] GUI: canais 03 (Resíduos) e 04 (Startup) ligados ao Core
- [x] Modais de confirmação tematizados (limpar e cancelar limpeza) no estilo retro-futurista
- [x] Renomear `Core/Turns` para `Core/Targets` (namespace já era `Targets`)
- [x] Lixeira em lote (`IFileOperation`, 256 itens por chamada) e sem fallback de exclusão permanente
- [x] Cancelamento dentro de um alvo (progresso por lote; `CANCELAR` responde em segundos)
- [x] Elevação sob demanda para alvos privilegiados na GUI (worker via UAC, sem reiniciar)
- [x] Publish portátil (`scripts/publish.ps1`, win-x64 self-contained single-file)
- [x] Instalador (Inno Setup) e release no GitHub com os binários + checksums
- [x] Ícone do app (executável, janela, CLI e instalador) e versão centralizada nos assemblies

## Licença

[MIT](LICENSE)
