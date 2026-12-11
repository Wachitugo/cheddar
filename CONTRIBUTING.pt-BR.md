[English](CONTRIBUTING.md) | [Español](CONTRIBUTING.es.md) | **Português** | [简体中文](CONTRIBUTING.zh-CN.md)

# Guia de contribuição

Obrigado por querer melhorar o Cheddar! 🧀 Este guia explica como contribuir, desde informar o seu mouse até escrever um driver novo.

Ao participar, você concorda com o [Código de Conduta](CODE_OF_CONDUCT.md).

## Sumário

- [Formas de contribuir](#formas-de-contribuir)
- [Ambiente de desenvolvimento](#ambiente-de-desenvolvimento)
- [Estilo de código](#estilo-de-código)
- [Traduções](#traduções)
- [Commits](#commits)
- [Pull requests](#pull-requests)
- [Regra de segurança: gravação de configuração](#regra-de-segurança-gravação-de-configuração)
- [Capturar um protocolo](#capturar-um-protocolo)
- [Assinatura estável e permissões](#assinatura-estável-e-permissões)

## Formas de contribuir

### 🖱️ Informar um mouse novo

Mesmo que o seu mouse ainda não seja compatível, o seu relato é o primeiro passo para adicioná-lo. Com o receptor conectado e o mouse ligado, execute:

```sh
/Applications/Cheddar.app/Contents/MacOS/Cheddar --list
/Applications/Cheddar.app/Contents/MacOS/Cheddar --print
```

Abra uma issue com o formulário [**Meu mouse não aparece**](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) e cole as duas saídas. Informe também a marca, o modelo exato e se existe software oficial (Windows ou web). No Windows, use `Cheddar.exe --list | more` e o [formulário da beta para Windows](https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml).

### 🧪 Verificar um driver experimental

Os drivers 🧪 foram escritos a partir da documentação de outros projetos. Se você tem um desses mouses:

1. Execute `--print` com o mouse em diferentes níveis de carga.
2. Compare o resultado com o software oficial ou com o indicador do próprio mouse.
3. Comente numa issue de dispositivo se bate. Com uma confirmação em hardware, o driver passa para ✅.

### 🛠️ Adicionar um driver

Siga o passo a passo em [docs/ADDING_A_DRIVER.pt-BR.md](docs/ADDING_A_DRIVER.pt-BR.md): identificar o dispositivo, capturar o protocolo, implementar `BatteryDriver`, escrever testes e documentar.

### 🌍 Traduções

O app e a documentação estão em inglês, espanhol, português (Brasil) e chinês simplificado. Correções e idiomas novos são muito bem-vindos: veja [Traduções](#traduções).

### 📝 Documentação

Correções no README, no `docs/PROTOCOL.md` ou neste guia também são contribuições valiosas. Para mudanças pequenas, você pode abrir o PR diretamente.

## Ambiente de desenvolvimento

Requisitos: macOS 13 ou posterior e as Xcode Command Line Tools (`xcode-select --install`). Não é preciso o Xcode completo nem gerenciadores de pacotes.

```sh
git clone https://github.com/Wachitugo/cheddar.git
cd cheddar
make build      # compila build/Cheddar.app
make test       # testes de parsers e timeouts + verificação das traduções
make run        # compila e abre o app
```

| Caminho | Conteúdo |
|---|---|
| `Sources/Cheddar/Drivers/` | Um arquivo por família de receptores, `HIDChannel` e a arquitetura de configuração |
| `Sources/Cheddar/Core/` | Detecção de dispositivos, modelos, preferências, notificações e localização |
| `Sources/Cheddar/UI/` | Ícone da barra, cartões do menu, preferências e janela de configuração |
| `Resources/<idioma>.lproj/` | `Localizable.strings` de cada idioma |
| `Tests/` | Testes sem dependências (`make test`) |
| `scripts/` | Build, assinatura, testes, verificação de traduções e links, ícone, prévias e notas de versão |
| `windows/` | Beta para Windows (.NET 8); veja [windows/README.md](windows/README.md) |

Dica: `--list` e `--print` permitem depurar um driver sem abrir o app.

## Estilo de código

- Siga as [Swift API Design Guidelines](https://www.swift.org/documentation/api-design-guidelines/).
- **Sem dependências externas**: só frameworks do sistema (AppKit, SwiftUI, IOKit, Combine…).
- Identificadores e comentários novos em inglês. Todo texto de UI passa por `L("English text")` (veja [Traduções](#traduções)); nunca coloque um literal visível diretamente numa view.
- A saída da linha de comando (`--print`, `--list`…) continua em inglês e **não** é traduzida, para que os relatos nas issues sejam iguais para todos.
- Documente cada driver com um comentário `///` que descreva o protocolo e aponte a fonte.
- As funções de parsing devem ser **puras e estáticas** (`static func parse(_:)`) para poderem ser testadas.
- Nada de trabalho bloqueante na thread principal: as leituras HID vão na fila do `DeviceManager`.
- Compila sem warnings (`make build`).

## Traduções

O idioma de origem é o **inglês**: a chave é o próprio texto em inglês, então, se faltar uma tradução, aparece o inglês.

| Plataforma | Arquivos | Como usar |
|---|---|---|
| macOS | `Resources/{en,es,pt-BR,zh-Hans}.lproj/Localizable.strings` | `L("Measure DPI")`, `L("Configure %@", name)`; os argumentos são sempre `%@` (formate os números antes) e um sinal de porcentagem literal numa chave com formato é escrito `%%` |
| Windows | `windows/Cheddar.Windows/Strings.resx` + `Strings.{es,pt-BR,zh-Hans}.resx` | `L.T("Measure DPI")`, `L.T("Last checked: {0}", date)` |
| Docs | `README.md`, `README.es.md`, `README.pt-BR.md`, `README.zh-CN.md` (mesmo esquema em `CONTRIBUTING` e `docs/`) | O inglês é a versão principal; mantenha o seletor de idioma no topo de cada arquivo |

Ao adicionar ou mudar um texto de UI:

1. Escreva o texto em inglês no código com `L(…)` / `L.T(…)`.
2. Adicione a chave em **todos** os arquivos de idioma (se não puder traduzir, use o texto em inglês; outra pessoa traduz depois).
3. Execute `make test`: o `scripts/check-localization.sh` falha se faltar uma chave em algum idioma, se os placeholders não baterem ou se encontrar literais que não passam por `L()`.
4. Confira se as traduções longas (o português costuma ser o mais longo) cabem: o cartão do menu tem cerca de 270 pt de largura.

Para adicionar um **idioma novo**, crie `Resources/<código>.lproj/Localizable.strings` com todas as chaves, adicione o código a `CFBundleLocalizations` em `Resources/Info.plist` e a `AppLanguage` em `Sources/Cheddar/Core/Localization.swift`, crie `Strings.<código>.resx` e a entrada de `SatelliteResourceLanguages` no Windows e inclua-o em `LANGS` no `scripts/check-localization.sh`.

Use uma linguagem natural e técnica: mantenha termos como DPI, polling rate, HID, report, LOD e 2.4 GHz, e traduza "receiver" como receptor.

## Commits

Usamos [Conventional Commits](https://www.conventionalcommits.org/pt-br/v1.0.0/):

```
<tipo>(<escopo opcional>): <descrição no imperativo, em inglês>
```

| Tipo | Uso |
|---|---|
| `feat` | Funcionalidade nova (ex.: `feat(drivers): add SteelSeries Aerox 3 driver`) |
| `fix` | Correção de bug |
| `docs` | Somente documentação |
| `refactor` | Mudança de código sem mudar comportamento |
| `test` | Testes |
| `build` / `ci` | Scripts de build, Makefile ou GitHub Actions |
| `chore` | Manutenção |

## Pull requests

1. Faça um fork e crie uma branch a partir de `main`: `git checkout -b feat/driver-marca-modelo`.
2. Faça suas mudanças, com testes quando fizer sentido.
3. Confira se `make build` e `make test` passam sem warnings.
4. Atualize o `CHANGELOG.md` (seção *Unreleased*) e a documentação.
5. Abra o PR preenchendo o modelo. Se mexeu num driver, inclua a saída de `--print` em hardware real.
6. Responda à revisão. O merge é feito com squash.

Mantenha os PRs focados: um driver ou uma melhoria por PR.

## Regra de segurança: gravação de configuração

O Cheddar é **somente leitura** por padrão. Um comando malformado pode desconfigurar um mouse ou, no pior caso, deixá-lo inutilizável até reinstalar o firmware.

Por isso, **todo PR que grava configuração no mouse** (DPI, polling rate, botões, RGB, LOD, perfis…) exige:

1. 📼 **Evidência de captura do driver oficial** fazendo exatamente essa mudança (Wireshark + USBPcap no Windows, ou o registro do WebHID), anexada ou com link no PR.
2. 🖱️ **Teste em hardware real**: a mudança é aplicada, persiste como esperado e pode ser revertida. Informe o modelo, o firmware e o VID:PID.
3. 💾 **Backup e restauração**: antes de gravar, o driver lê e guarda a configuração atual, e existe uma forma documentada de restaurá-la.
4. Só são declarados em `capabilities(for:)` os recursos que cumprem os três pontos.

PRs que não cumprem essas condições não são aceitos, mesmo que o código pareça correto.

## Capturar um protocolo

Os ajustes de hardware (estágios de DPI, polling rate, LOD, debounce, angle snapping, ripple, motion sync, repouso, RGB, perfis e botões na memória do mouse) são habilitados modelo por modelo com uma captura do software oficial. Na janela **Configurar…**, cada ajuste diz se há um *"protocolo documentado, não verificado"* para o seu modelo (outro projeto o descreveu) ou se está *"sem protocolo para este modelo"*.

**Como capturar:**

1. **Driver web (WebHID), se a sua marca tiver** (ATK HUB, Pulsar, VXE, LAMZU…): abra no Chrome, abra as ferramentas de desenvolvedor e, no console, registre os envios antes de conectar o mouse:
   ```js
   const s = HIDDevice.prototype.sendReport, f = HIDDevice.prototype.sendFeatureReport;
   HIDDevice.prototype.sendReport = function (id, d) { console.log('OUT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return s.call(this, id, d); };
   HIDDevice.prototype.sendFeatureReport = function (id, d) { console.log('FEAT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return f.call(this, id, d); };
   ```
2. **Driver para Windows:** instale o [Wireshark](https://www.wireshark.org/) com **USBPcap**, inicie a captura no barramento do receptor e abra o software oficial. O [guia para testers do Windows](docs/WINDOWS-BETA-TESTING.pt-BR.md#5-opcional-avançado-capturar-o-protocolo-com-wireshark--usbpcap) tem os passos detalhados.
3. **Faça uma mudança de cada vez** e anote: por exemplo, DPI 800 → 1600, depois polling 1000 → 500 Hz e depois volte aos valores originais. Faça também uma **leitura** (abrir o programa sem mudar nada), porque assim se vê como a configuração atual é lida.
4. Abra uma [issue de dispositivo](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) com o VID:PID (`--list`), o modelo, o firmware, a lista de mudanças em ordem e o arquivo `.pcapng` ou o registro do console.

Com isso dá para implementar o ajuste cumprindo a [regra de segurança](#regra-de-segurança-gravação-de-configuração).

## Assinatura estável e permissões

O macOS guarda as permissões de Privacidade (*Monitoramento de Entrada*, *Acessibilidade*) associadas à **assinatura** do app. Com assinatura *ad-hoc* (`codesign --sign -`), cada compilação tem uma assinatura diferente e o macOS a trata como outro app: as permissões se perdem a cada versão.

Para evitar isso, o Cheddar pode ser assinado com um certificado **autoassinado** estável, "Cheddar Self-Signed":

- `scripts/make-signing-cert.sh` gera o certificado (em `signing/`, ignorado pelo git) e explica como guardá-lo como secrets do GitHub (`MACOS_CERT_P12`, `MACOS_CERT_PASSWORD`).
- A CI o importa num keychain temporário e assina com ele quando os secrets existem; caso contrário, assina *ad-hoc*.
- Localmente, `scripts/sign.sh` (usado por `make build`, `make dist` e `make dmg`) usa a identidade de `CODESIGN_IDENTITY` ou, se existir no seu keychain, "Cheddar Self-Signed". `CODESIGN_IDENTITY=-` força ad-hoc.

Não substitui um Developer ID da Apple: o Gatekeeper continua pedindo para **Abrir** o app na primeira vez. Só mantém a identidade do app estável entre versões.

---

Dúvidas? Abra uma [discussão](https://github.com/Wachitugo/cheddar/discussions). Obrigado por contribuir! 🧀
