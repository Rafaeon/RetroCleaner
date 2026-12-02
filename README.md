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
  Residuals/             # canal 03: pastas órfãs, registro, serviços e tarefas
  Startup/               # canal 04: Run/RunOnce, pasta Startup, tarefas e Winlogon
  Support/               # helpers compartilhados (CSV do PowerShell)
  Turns/                 # 12 alvos de limpeza (port do CLICleaner v1)
  Utilities/             # BytesFormatter etc.
src/RetroCleaner.Cli/    # interface de linha de comando
src/RetroCleaner.App/    # GUI WPF (4 canais: limpeza, disco, resíduos e startup)
  Controls/              # SegmentBar (barra de progresso segmentada)
  Theme/                 # tema configurável + presets + theme.json
  ViewModels/            # CleanViewModel, DiskViewModel, ResidueViewModel, StartupViewModel
  Views/                 # CleanView, DiskView, ResidueView, StartupView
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

### Tema

O visual é retro-futurista (estilo Teenage Engineering) e o tema é configurável: o botão **TEMA** cicla entre presets (TE Orange, Terminal Green, Amber CRT, Ice Blue) e grava em:

```
%APPDATA%\RetroCleaner\theme.json
```

O arquivo aceita qualquer cor hexadecimal e uma lista de fontes com fallback (`Departure Mono, JetBrains Mono, Cascadia Mono, Consolas`). Se o arquivo estiver ausente ou corrompido, o app volta ao preset TE Orange.

## Testes e CI

```powershell
dotnet test tests/RetroCleaner.Core.Tests/RetroCleaner.Core.Tests.csproj -c Release
```

CI roda em todo push/PR no `windows-latest` com .NET 10 (build + test).

## Roadmap

- [x] Core de limpeza + análise de disco (port do CLICleaner v1)
- [x] CLI (`clean`, `disk`)
- [x] GUI WPF: shell navegável, tema configurável, canais 01 e 02
- [x] Core do canal 03 (Resíduos): pastas órfãs, entradas de desinstalação, serviços e tarefas agendadas
- [x] Core do canal 04 (Startup): Run/RunOnce, pasta Startup, tarefas de logon e Winlogon, com assinatura/risco
- [x] CLI `startup`
- [x] GUI: canais 03 (Resíduos) e 04 (Startup) ligados ao Core
- [ ] Renomear `Core/Turns` para `Core/Targets` (namespace já é `Targets`)
- [ ] Elevação sob demanda para alvos privilegiados na GUI
- [ ] Empacotamento (instalador/portable) e publicação no GitHub

## Licença

MIT
