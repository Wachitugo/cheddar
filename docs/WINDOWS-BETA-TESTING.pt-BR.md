[English](WINDOWS-BETA-TESTING.md) | [Español](WINDOWS-BETA-TESTING.es.md) | **Português** | [简体中文](WINDOWS-BETA-TESTING.zh-CN.md)

# Guia para testar o Cheddar no Windows (beta)

Obrigado por ajudar! 🧀 Este guia leva uns 10 minutos. Você não precisa saber programar.

O Cheddar **só lê** a bateria: não muda nada no mouse nem no sistema, não pede permissões de administrador e é removido apagando a pasta.

## 1. Baixar e instalar

- **Instalador (recomendado):** [`Cheddar-Setup.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup.exe), ou [`Cheddar-Setup-arm64.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup-arm64.exe) se o seu PC for ARM/Snapdragon.
- **Portátil:** [`Cheddar-Windows.zip`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows.zip) ([ARM64](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows-arm64.zip)). Descompacte numa pasta normal (não execute de dentro do zip).

O instalador é só para o seu usuário, não pede permissões de administrador e pode ser removido em **Configurações → Aplicativos → Aplicativos instalados**.

## 2. Abrir o app

1. Abra `Cheddar-Setup.exe` (ou `Cheddar.exe` do zip).
2. Se aparecer **"O Windows protegeu o computador"**, clique em **Mais informações** → **Executar assim mesmo**. Aparece porque o app não tem uma assinatura paga da Microsoft.
3. No instalador, escolha seu idioma e clique em **Instalar**, e depois em **Abrir o Cheddar**. Nas próximas vezes, abra pelo **menu Iniciar**.
4. Procure o ícone do mouse ao lado do relógio (se não estiver lá, abra a seta **^** da bandeja).

## 3. O que testar

Marque o que funciona e o que não funciona:

- [ ] O ícone aparece na bandeja?
- [ ] Ao clicar, o menu mostra o seu mouse com uma porcentagem?
- [ ] A porcentagem bate com a do programa oficial do fabricante (se você tiver)?
- [ ] Desconecte e reconecte o receptor: o menu se atualiza em alguns segundos?
- [ ] **Medir DPI…**: com uma régua, deslize o mouse 10 cm. O resultado é parecido com o DPI configurado?
- [ ] **Medir polling rate…**: mostra um valor razoável (125 / 500 / 1000 Hz…)?
- [ ] **Preferências…**: mude o limite de bateria baixa e "Mostrar a porcentagem no ícone". A mudança é aplicada?
- [ ] **Preferências → Idioma**: escolha outro idioma e clique em **Reiniciar o Cheddar**. O app abre de novo nesse idioma?
- [ ] Algum erro, travamento ou janela estranha?

## 3b. Bateria na barra de tarefas (novo na 1.3.0)

O Windows oculta os ícones novos atrás da seta **^**. Agora o Cheddar oferece várias formas de manter a bateria à vista:

- [ ] **Ícone da bandeja:** é um mouse que se enche de queijo conforme a bateria (vermelho quando está baixa); em **Preferências → Janela e ícone** você pode mostrar o número no lugar. Dá para ver bem na sua barra de tarefas (tema escuro e claro, escala 100 % / 125 % / 150 %)?
- [ ] **Guia para fixar:** se o ícone estiver oculto atrás de **^**, o Cheddar mostra um aviso («Deixe a bateria sempre à vista») e um banner em **Dispositivos**? **Abrir configurações da barra de tarefas** leva à página certa? Depois de fixar, o banner some em menos de um minuto?
- [ ] **Botão da barra de tarefas:** com a janela do Cheddar aberta ou minimizada, o queijo do ícone corresponde à bateria, e aparece uma linha vermelha quando está baixa? Dica: **Preferências → Ao fechar a janela → Minimizar para a barra de tarefas** mantém o botão lá.
- [ ] **Widget:** aparece um mouse pequeno com a porcentagem ao lado do relógio em todos os monitores? Teste a seção **Widget**: mude o lugar, o estilo e as cores, e depois arraste-o pela barra de tarefas e para fora dela, para deixá-lo flutuando. Ele continua onde você deixou ao reiniciar o Cheddar? Ele pisca alguma vez? Ele some com um jogo ou vídeo em tela cheia e com a barra de tarefas em ocultação automática? Cobre outros ícones? Se puder, teste a barra em cima ou nas laterais (Windows 10).
- [ ] Reinicie o Windows Explorer (Gerenciador de Tarefas → Windows Explorer → Reiniciar): o ícone e o widget voltam?

Anexe uma captura da área da barra de tarefas. Se o guia para fixar o ícone não funcionar como esperado, abra o Cheddar pelo PowerShell com `$env:CHEDDAR_DEBUG_TASKBAR = "1"; .\Cheddar.exe` e anexe o arquivo `%TEMP%\cheddar-taskbar.txt`.

## 4. Enviar os resultados

1. Na pasta do Cheddar (com o instalador: cole `%LOCALAPPDATA%\Programs\Cheddar` na barra de endereços do Explorador de Arquivos), clique com o botão direito num espaço vazio → **Abrir no Terminal** (ou digite `powershell` na barra de endereços do Explorador de Arquivos e pressione Enter).
2. Execute estes comandos e copie a saída completa (ela está em inglês de propósito, para que todos os relatos sejam iguais):

   ```powershell
   .\Cheddar.exe --version | Out-Host
   .\Cheddar.exe --list | Out-Host
   .\Cheddar.exe --print | Out-Host
   ```

3. Abra uma issue com o formulário **"Teste da beta para Windows"**: <https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml> e cole tudo, junto com a marca e o modelo exatos do seu mouse e a sua versão do Windows.

Se você não tem conta no GitHub, envie o texto para quem pediu o teste.

## 5. (Opcional, avançado) Capturar o protocolo com Wireshark + USBPcap

Isso ajuda o Cheddar a aprender a ler (e, no futuro, configurar) mouses que ele ainda não entende, por exemplo o **DPI do AJAZZ AJ159 Pro**. Só é preciso o programa oficial do fabricante e uns 15 minutos.

> A captura guarda **só** o tráfego USB do mouse escolhido. Ela não contém senhas nem o que você digita se filtrar pelo mouse, mas revise antes de compartilhar se capturar o barramento inteiro.

1. **Instale o Wireshark** a partir de <https://www.wireshark.org/download.html>. Durante a instalação, marque **"Install USBPcap"** e reinicie o PC quando for pedido.
2. **Instale o programa oficial** do seu mouse (por exemplo, o driver da AJAZZ para o AJ159 Pro) e confira se ele o detecta.
3. **Descubra o VID do mouse:** execute `.\Cheddar.exe --list | Out-Host` e anote o `VID:PID` do seu receptor (por exemplo, `3151:402D` → VID `0x3151`).
4. **Comece a capturar:** abra o Wireshark e clique duas vezes na interface **USBPcap1** (se houver várias, use a que mostra tráfego quando você move o mouse).
5. **Encontre o seu mouse:** com a captura em andamento, **desconecte e reconecte o receptor** (assim o Windows lê os descritores de novo). Digite `usb.idVendor == 0x3151` na barra de filtro (troque o número pelo seu VID) e pressione Enter. No pacote que aparecer, veja o campo **Device address** (`usb.device_address`), por exemplo `7`. Depois mude o filtro para `usb.device_address == 7` para ver só o tráfego do seu receptor.
6. **Grave estas ações, uma de cada vez**, esperando ~3 segundos entre elas e anotando o horário ou a ordem:
   1. Abrir o programa oficial (ele lê a configuração atual).
   2. Mudar o DPI de um estágio (por exemplo, de 800 para 1600) e **salvar/aplicar**.
   3. Voltar ao valor anterior.
   4. Mudar o polling rate (por exemplo, de 1000 para 500 Hz) e aplicar; depois voltar ao valor original.
   5. (Se existir) mudar o debounce, o LOD ou o tempo de repouso, e voltar ao original.
7. **Pare a captura** (quadrado vermelho) e salve: **Arquivo → Salvar como… → formato `pcapng`** (por exemplo, `aj159pro-dpi.pcapng`).
8. **Envie:** anexe a uma issue nova (arraste o arquivo; se o GitHub não aceitar `.pcapng`, compacte em `.zip`) junto com a lista de ações e os valores usados.

Com isso a configuração pode ser implementada com segurança: o Cheddar só vai enviar comandos que foram vistos numa captura real e verificados em hardware (veja o [CONTRIBUTING](../CONTRIBUTING.pt-BR.md#capturar-um-protocolo)).
