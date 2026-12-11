[English](ADDING_A_DRIVER.md) | [Español](ADDING_A_DRIVER.es.md) | **Português** | [简体中文](ADDING_A_DRIVER.zh-CN.md)

# Como adicionar suporte a um mouse

Este guia explica como adicionar uma marca ou um receptor novo ao Cheddar.

## 1. Identifique o dispositivo

Conecte o receptor, ligue o mouse e execute:

```sh
make build
build/Cheddar.app/Contents/MacOS/Cheddar --list
```

Anote o **VID:PID** e as coleções (`Page:Usage` e a lista `Collections`; `--list --verbose` também mostra o report descriptor). Quase sempre a bateria é consultada por uma coleção *vendor* (usage page `0xFF00`–`0xFFFF`), e não pela do mouse (`0001:0002`). No macOS, uma interface USB pode ter várias coleções e só a primeira é a "primária": a que você precisa pode ser secundária.

Para ver mais detalhes (descritor HID e tamanho dos reports):

```sh
ioreg -r -c IOHIDDevice -l | grep -A40 '"Product" = "NOME DO RECEPTOR"' \
  | grep -E 'PrimaryUsage|Max.*ReportSize|ReportDescriptor'
```

## 2. Descubra o protocolo

Do mais fácil ao mais difícil:

1. **Procure documentação existente.** Muitos receptores compartilham o chip entre marcas (SONiX, Compx, Beken, Xenta, XCTECH…).
   Procure o VID:PID no GitHub (`gh search code "0x1d57"`) e em projetos como Solaar, openrazer, libratbag ou
   ajazz-control-center. **Não copie código com licenças incompatíveis com a MIT**: reimplemente a partir da descrição do protocolo.
2. **Driver web (WebHID).** Se o fabricante tem um configurador web, abra-o no Chrome, abra DevTools → Console e
   envolva as funções do WebHID para registrar o tráfego:

   ```js
   for (const fn of ['sendReport', 'sendFeatureReport', 'receiveFeatureReport']) {
     const orig = HIDDevice.prototype[fn];
     HIDDevice.prototype[fn] = async function (...args) {
       const r = await orig.apply(this, args);
       console.log(fn, args[0], args[1] && [...new Uint8Array(args[1].buffer ?? args[1])]
         .map(b => b.toString(16).padStart(2, '0')).join(' '), r && new Uint8Array(r.buffer));
       return r;
     };
   }
   ```

   Depois recarregue a página do driver e procure a consulta que se repete periodicamente (costuma ser a de bateria).
3. **Driver para Windows + Wireshark/USBPcap.** Instale o [USBPcap](https://desowin.org/usbpcap/), capture enquanto abre
   o software oficial e filtre com `usb.transfer_type == 0x02 || usbhid.setup.bRequest == 0x09`.
   Compare capturas com níveis de bateria diferentes (por exemplo, com o mouse carregando) para identificar o byte da porcentagem.
   O [guia para testers do Windows](WINDOWS-BETA-TESTING.pt-BR.md#5-opcional-avançado-capturar-o-protocolo-com-wireshark--usbpcap) mostra o passo a passo.

## 3. Implemente o driver

Crie `Sources/Cheddar/Drivers/MarcaModeloDriver.swift`:

```swift
import Foundation

/// Marca X com receptor Y (`VVVV:PPPP`).
/// Protocol: <describe the request and the response, and link the source>.
struct MarcaModeloDriver: BatteryDriver {
    let id = "marca-modelo"
    let displayName = "Marca (Y receiver)"
    let brand = "Marca"
    let status = DriverStatus.experimental   // mude para .verified só com teste em hardware

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0xVVVV && info.productID == 0xPPPP && info.has(page: 0xFF00)
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        // Pedido por feature report…
        channel.setFeature(reportID: 0, [0x01, 0x02] + [UInt8](repeating: 0, count: 62))
        usleep(40_000)
        guard let frame = channel.getFeature(reportID: 0, length: 64) else { return nil }
        return Self.parse(frame)
        // …ou por output report com resposta num input report:
        // return channel.listen(timeout: 1, send: { channel.setOutput(reportID: 0, query) }, accept: Self.parse)
    }

    /// Função pura: fácil de testar em Tests/DriverTests.swift.
    static func parse(_ frame: [UInt8]) -> BatteryReading? {
        guard frame.count > 5, (1...100).contains(frame[5]) else { return nil }
        return BatteryReading(percent: Int(frame[5]), charging: nil)
    }
}
```

Depois:

1. Registre-o em `DriverRegistry.all` (`Drivers/BatteryDriver.swift`). Drivers mais específicos vêm antes.
2. Adicione testes do parser em `Tests/DriverTests.swift` usando **frames reais** e execute `make test`.
3. Documente o protocolo em `docs/PROTOCOL.md` (em inglês) e adicione a linha na tabela de compatibilidade dos READMEs (`README.md` e as traduções).
4. Se o driver tiver textos visíveis novos, use `L("…")` e adicione-os aos `Localizable.strings` (veja [Traduções](../CONTRIBUTING.pt-BR.md#traduções)).

Se quiser também no Windows, porte o parser para `windows/Cheddar.Core/Drivers/` com os mesmos frames em `windows/Cheddar.Windows.Tests/`.

### Regras

- **Somente leitura.** Envie apenas consultas de estado. Se não sabe o que um comando faz, não o envie.
- **Timeouts curtos.** `read()` deve retornar em poucos segundos, mesmo com o mouse dormindo.
- **`matches()` estrito.** Filtre por VID, PID e coleção. Vários VIDs são compartilhados entre teclados e mouses. Use `info.has(page:usage:)`, que verifica todas as coleções da interface, e não `info.usagePage`, que é só a primária.
- **0 ≠ sem dado.** Muitos receptores respondem 0 enquanto não têm leitura do mouse: retorne `nil`.

## 4. Configuração (DPI, polling, botões…)

A configuração é implementada com `ConfigurableDriver` (`Drivers/ConfigurableDriver.swift`):

```swift
extension MarcaModeloDriver: ConfigurableDriver {
    func capabilities(for info: HIDDeviceInfo) -> Set<MouseCapability> { [.pollingRate] }
    func readConfig(_ info: HIDDeviceInfo) -> MouseConfig? { /* … */ }
    func apply(_ change: ConfigChange, to info: HIDDeviceInfo) throws { /* … */ }
}
```

Um recurso **só é declarado** quando cumpre tudo isto:

1. Captura do tráfego do **driver oficial** fazendo essa mudança, anexada ao PR.
2. Teste em **hardware real**: a mudança é aplicada e pode ser revertida.
3. Mecanismo para **fazer backup e restaurar** a configuração anterior.

Enquanto isso, a janela **Configurar…** mostra o recurso como "Requer o protocolo do fabricante".
