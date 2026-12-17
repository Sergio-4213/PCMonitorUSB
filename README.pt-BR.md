# PC Monitor USB 2.5

[English](README.md)

O PC Monitor USB transforma um celular Android compatível em um painel leve de monitoramento, **tela do que está tocando e Stream Deck caseiro** para o Windows, por USB. O funcionamento normal não depende de Wi-Fi, internet, nuvem, conta, telemetria ou assinatura.

## Novidades da versão 2.5

- **Aba MÍDIA:** mostra o que está tocando no PC (Spotify, navegador, VLC… qualquer app que use o controle de mídia do Windows) com capa, título, artista, progresso, anterior / tocar-pausar / próxima, mudo e volume do Windows.
- **Aba DECK:** grade de botões configurável com ícones e cores, até 8 páginas (deslize para os lados) e grades de 3×2 a 6×3. Em **EDITAR** você escolhe ação, nome, ícone, cor e posição de cada botão no próprio celular.
- **Editor de botões no Windows:** até 12 botões personalizados que abrem um programa, um site ou enviam um atalho de teclado **gravado pressionando as teclas**. Teclas livres F13–F24 para OBS/Discord/jogos, 32 ícones iguais aos do celular, **Testar no PC**, verificação em tempo real e desfazer.
- **Modo painel dedicado (PCMonitorOS):** o celular pode iniciar direto no painel como tela inicial, com menu administrativo protegido por PIN e debloat reversível em etapas. Veja [docs/PCMONITOROS.md](docs/PCMONITOROS.md).
- Tipografia mais limpa (números que não "pulam"), barra de abas escura, status do servidor e do celular no cabeçalho do Windows e configurações organizadas em seções.

A lista completa está no [CHANGELOG](CHANGELOG.md).

## Principais recursos

- Temperatura, uso, clock atual e potência da CPU, quando disponibilizados pelo hardware.
- Temperatura, hotspot, uso, clocks do núcleo e da VRAM, memória, potência e ventoinha da GPU, quando disponíveis.
- RAM, tráfego de rede opcional e atividade do disco.
- FPS real do jogo em primeiro plano medido pelo componente oficial PresentMon incorporado; nenhum FPS estimado ou inventado.
- Três modos no celular — **Monitor**, **Mídia** e **Deck** — nas orientações vertical e horizontal.
- Mídia, volume, área de trabalho, captura de tela, visão de tarefas, bloqueio, Explorador, Calculadora, Configurações, Gerenciador de Tarefas, Steam, AMD Software e até 12 ações personalizadas permitidas.
- O painel acompanha automaticamente a cor de destaque do Windows.
- Detecção USB, `adb reverse`, instalação/atualização do APK e abertura automática após a autorização inicial.
- Servidor local restrito a `127.0.0.1`.
- Interface em português do Brasil e inglês no Windows e no Android.
- Tela local e opcional de Wake-on-LAN para ligar o PC pelo celular quando o painel USB estiver desconectado.

## Interface no celular

As imagens abaixo foram capturadas na orientação horizontal do APK de lançamento em execução em um Samsung Galaxy J4 Core real. Os valores dos sensores são exemplos ao vivo e variam conforme o computador e a carga de trabalho.

| Monitor | Deck |
| --- | --- |
| <img src="docs/screenshots/monitor-landscape.png" alt="Modo Monitor na orientação horizontal" width="680"> | <img src="docs/screenshots/deck-landscape.png" alt="Modo Deck com botões e ícones" width="680"> |

| Deck — modo de edição | Desconectado / Wake-on-LAN |
| --- | --- |
| <img src="docs/screenshots/deck-edit-landscape.png" alt="Modo de edição do Deck com grade, páginas e padrão" width="680"> | <img src="docs/screenshots/wake-on-lan-landscape.png" alt="Tela horizontal para ligar o computador" width="680"> |

Consulte a [galeria completa da interface Android](docs/ANDROID-GALLERY.md) para ver a descrição de cada tela.

## Idioma

Na primeira execução, o aplicativo Windows acompanha o idioma de exibição do Windows: sistemas em português usam português; os demais usam inglês. É possível alterar essa escolha em **Configurações > Idioma**, selecionando **Automático (Windows)**, **Português** ou **English**. Feche e abra novamente o aplicativo Windows depois de mudar essa opção.

O idioma escolhido no Windows é enviado pela API local USB, e o painel Android passa a usar o mesmo idioma automaticamente. Nenhum serviço de tradução on-line é utilizado.

## Configuração inicial

1. No celular, ative **Opções do desenvolvedor** tocando sete vezes em **Número da versão**.
2. Ative **Depuração USB**.
3. Execute `PCMonitorServer.exe` e aceite a solicitação de administrador. O acesso elevado amplia a leitura dos sensores.
4. Clique em **Configurar celular**. No primeiro uso, autorize o download oficial do Android Platform-Tools.
5. Conecte o celular usando um cabo USB com suporte a dados.
6. Desbloqueie o celular, aceite a chave RSA e marque **Sempre permitir deste computador**.
7. Aguarde a instalação e a abertura automáticas do APK.

Depois disso, o uso diário consiste apenas em ligar o computador e conectar o cabo USB. O mesmo cabo transporta os dados e alimenta o celular.

## Aplicativo Windows

A página **Visão geral** mostra a configuração realmente identificada no PC: versão do Windows, placa-mãe, CPU, GPU principal e GPUs adicionais, além da RAM instalada. Ela também oferece **Ligar/Desligar servidor** e **Configurar celular**. Ao minimizar ou fechar a janela, o aplicativo vai para a área de notificação e deixa de aparecer na barra de tarefas.

A página **Sensores** lista hardware, tipo, valor e identificadores estáveis. Ela também exporta `sensors.txt` para diagnóstico. O LibreHardwareMonitor é a fonte principal; valores ausentes aparecem como `--` e nunca são inventados.

Em computadores nos quais a temperatura, o clock ou a potência da CPU exigem acesso de baixo nível, **Ampliar suporte aos sensores** pode baixar o instalador oficial do PawnIO após confirmação explícita e verificação do SHA-256. O PC Monitor USB nunca reinicia o computador automaticamente.

A página **Botões** é o editor do Stream Deck. A lista à esquerda mostra cada botão com ícone e estado (**no celular**, **desligado** ou **verificar**); o editor à direita mostra uma prévia como no celular e permite:

1. Clicar em **+ Novo botão personalizado**.
2. Escolher **Abrir programa** (Procurar… um `.exe` ou atalho `.lnk` do Menu Iniciar), **Abrir site** (`https://` ou `steam://`; o nome vira o do site) ou **Atalho de teclado** (clique na caixa e pressione as teclas; **Tecla livre ▾** oferece F13–F24).
3. Escolher um dos 32 ícones, clicar em **Testar no PC** e depois em **Salvar botões** (ou Ctrl+S). O celular recebe os botões novos em alguns segundos.

<img src="docs/screenshots/windows-buttons.png" alt="Aba Botões do Windows: lista e editor de botões" width="760">

Posição, cor e páginas são arrumadas no celular (**DECK › EDITAR**). Caminhos, sites e atalhos ficam no PC; o celular só envia o identificador do botão.

## Painel Android

- **Monitor** prioriza informações detalhadas de CPU, GPU, RAM e VRAM.
- **Mídia** mostra o que está tocando no PC com capa, progresso, controles, mudo e volume. Sem mídia ativa, mostra `--` e uma dica.
- **Deck** mostra a grade de botões configurável; a linha acima mostra a música atual ou um resumo de CPU, GPU e RAM. Toque longo ou **EDITAR** para alterar um botão; deslize para os lados para trocar de página.
- As orientações vertical e horizontal possuem layouts próprios.
- O menu `⋮` controla somente o brilho da tela do aplicativo e o modo opcional de proteção.
- Se a comunicação for perdida, os valores antigos são substituídos por `--` e ficam visualmente escurecidos.
- Com o FPS habilitado, `FPS --` permanece visível até um jogo em primeiro plano produzir frames reais; depois o valor medido é atualizado.
- Com o Wake-on-LAN habilitado, o painel desconectado muda para uma tela exclusiva **Ligar computador**. O celular guarda apenas o nome do PC, MAC da Ethernet e broadcast da sub-rede recebidos pela API USB autenticada.
- A tela de Wake-on-LAN mantém o display Android continuamente ligado para o botão ficar sempre disponível.
- O cabeçalho mostra um relógio em tempo real, sincronizado com a hora e o formato de 12/24 horas configurados no próprio Android. Ele continua funcionando sem PC, USB, Wi-Fi ou internet.

## FPS real do jogo

Habilite **Configurações > FPS real do jogo (PresentMon)** e feche e abra novamente o aplicativo Windows. O PC Monitor USB extrai o console oficial PresentMon 2.5.1 incorporado para `%LOCALAPPDATA%\PCMonitorUSB\presentmon`, verifica o SHA-256 fixo antes de executar e inicia uma coleta ETW oculta com prioridade abaixo do normal. O servidor seleciona somente frames recentes pertencentes ao processo dono da janela em primeiro plano e publica o FPS medido pela API USB autenticada existente.

A linha permanece como `FPS --` enquanto nenhum jogo compatível estiver em primeiro plano. O PresentMon suporta caminhos comuns de apresentação DirectX, OpenGL e Vulkan, mas anticheats, jogos protegidos, acesso remoto, monitores virtuais ou modos incomuns de renderização podem limitar a medição. A coleta não injeta código no jogo e não cria uma porta de rede.

## Ligar o PC pelo celular

O Wake-on-LAN é opcional e usado somente enquanto o PC está desligado; o monitoramento e os controles normais continuam funcionando somente pelo USB.

1. Conecte o PC ao roteador por cabo Ethernet. O celular pode usar o Wi-Fi desse mesmo roteador.
2. Habilite Wake-on-LAN ou **Resume by PCI-E/Networking Device** no firmware do PC e **Wake on Magic Packet** no adaptador Ethernet do Windows.
3. Em **Configurações**, mantenha **Mostrar 'Ligar computador' no celular quando desconectado** habilitado.
4. Ative **Iniciar com Windows** para o servidor, ADB reverse e painel Android reconectarem automaticamente após o PC iniciar.
5. Conecte o celular uma vez com o servidor em execução. A configuração autenticada ficará guardada privadamente no APK.

Quando o USB desaparecer, abra ou mantenha o aplicativo Android na tela e toque em **Ligar computador**. O APK prende o socket à rede Wi-Fi e envia uma sequência reforçada de magic packets para o broadcast configurado, para o broadcast calculado da rede Wi-Fi atual e para `255.255.255.255`, usando apenas as portas UDP fixas 9 e 7. Ele não acessa internet, nuvem nem relay público.

Na MSI B550M PRO-VDH WIFI, confirme em **Settings > Advanced > Wake Up Event Setup** que **Resume By PCI-E Device** está habilitado. Em **Power Management Setup**, mantenha **ErP Ready** desabilitado para a controladora Ethernet continuar energizada após o desligamento. O Windows deste PC já foi validado com inicialização rápida desabilitada, Realtek armada pelo `powercfg`, **Wake on Magic Packet** e **Shutdown Wake-on-LAN** habilitados. A BIOS não pode ser modificada com segurança pelo aplicativo; essa confirmação deve ser feita manualmente na próxima reinicialização conveniente.

## Segurança

O celular envia somente IDs de comandos permitidos. Ele não pode enviar caminhos arbitrários, PowerShell, CMD ou comandos de shell. Os destinos de ações personalizadas ficam armazenados e são validados no Windows. O controle de mídia aceita somente `play_pause`, `next` e `previous`; o volume aceita apenas 0–100 ou mudo, com limite de frequência. **Testar no PC** existe somente na janela local do Windows.

O servidor HTTP escuta somente em `127.0.0.1`; o transporte USB usa ADB reverse autenticado. Todos os endpoints `/api/*` exigem um token temporário de 192 bits, recriado sempre que o servidor Windows é iniciado. As requisições possuem limite rígido de tamanho, os comandos têm limitação de frequência e tokens duplicados ou inválidos são rejeitados. Não há exposição pública, encaminhamento de portas no roteador, UPnP, analytics ou telemetria.

O Wake-on-LAN não adiciona uma porta de entrada. O APK valida o MAC e o destino IPv4 fornecidos pelo servidor antes de enviar somente broadcasts locais pelas portas UDP internas e fixas 9 e 7. O celular não pode escolher um destino pela API de comandos.

O executável PresentMon incorporado está fixado na versão 2.5.1 e é verificado pelo SHA-256 oficial `9BEC3083069F58F911E6A512F4806DB51A27BD096103087BC1D05EF54C80A191` sempre que precisa ser extraído. Consulte [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Quando a inicialização automática é ativada, a tarefa elevada aponta para uma cópia protegida em Arquivos de Programas, e não para um EXE portátil gravável pelo usuário. Consulte [SECURITY.md](SECURITY.md) e o [relatório de testes de segurança](docs/SECURITY-REPORT.md).

## Compatibilidade

- Windows 10 versão 1809 ou superior / Windows 11, x64 (a aba Mídia usa a API de sessões de mídia do Windows).
- Hardware AMD, Intel ou NVIDIA compatível com o LibreHardwareMonitor.
- Android 5.0/API 21 ou superior; o Android 8.1 Go é um dos alvos principais.
- O uso normal não exige Android Studio nem instalação separada do ADB.

A disponibilidade exata dos sensores depende da placa-mãe, GPU, firmware e driver. O aplicativo não modifica BIOS, PBO, overclock, undervolt, drivers, plano de energia ou ajustes da GPU.

## Dados locais

- Configuração: `%LOCALAPPDATA%\PCMonitorUSB\config.json`
- Log rotativo: `%LOCALAPPDATA%\PCMonitorUSB\logs\app.log`
- Platform-Tools: `%LOCALAPPDATA%\PCMonitorUSB\platform-tools`

## Compilação

O Windows exige o SDK do .NET 8:

```powershell
dotnet publish Windows\PCMonitorServer\PCMonitorServer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o Release-v2.5.1
```

Testes (unidade, API local e um teste de interface do Windows que salva um atalho gravado): `dotnet run --project Windows\PCMonitorServer.Tests -c Release`.

O Android exige JDK 17, Gradle 8.x e Android SDK 34. Execute `assembleRelease`; a assinatura lê um `signing.properties` local que nunca vai para o repositório. O APK e o servidor Windows precisam ter a mesma versão principal (por exemplo 2.5.x).

Referências: [ADB reverse](https://developer.android.com/develop/ui/views/layout/webapps/access-local-server), [Android Debug Bridge](https://developer.android.com/tools/adb), [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), [documentação do console PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md), [comportamento do Wake-on-LAN no Windows](https://learn.microsoft.com/en-us/troubleshoot/windows-client/setup-upgrade-and-drivers/wake-on-lan-feature) e [manual da MSI B550M PRO-VDH WIFI](https://download.msi.com/archive/mnu_exe/mb/B550MPRO-VDHWIFI_B550MPRO-VDHWIFI6.pdf).
