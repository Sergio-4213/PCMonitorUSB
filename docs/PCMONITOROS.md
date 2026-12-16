# PCMonitorOS

> 🇧🇷 Português abaixo · 🇺🇸 [English](#english)

PCMonitorOS é o **modo dedicado** do PCMonitorUSB: transforma um Android antigo num painel
fixo de monitoramento + controle do PC, que liga direto no painel, sem launcher, sem barras e
sem depender de conta ou nuvem. O Android continua por baixo, só que praticamente invisível.

## Arquitetura escolhida: Abordagem A (Android original, dedicado e otimizado)

| Abordagem | Avaliação para o SM-J410G (J4 Core) | Decisão |
|---|---|---|
| **A — Android original dedicado** | Funciona sem root, 100% reversível, mantém drivers/firmware Samsung (touch, carga, térmico) intactos. | ✅ Adotada |
| B — ROM AOSP mínima | Não há LineageOS/AOSP oficial para `j4corelte`; builds não oficiais com kernel/vendor incertos para msm8937 + 860 MB de RAM. Exigiria flash de partições com risco de brick e perderia proteções térmicas validadas. | ❌ Não vale o risco |
| C — Linux embarcado / postmarketOS | `samsung-j4corelte` não tem port funcional com tela/touch/USB gadget estáveis. | ❌ Sem suporte comprovado |

O bootloader deste aparelho já está desbloqueado (`ro.boot.flash.locked=0`), mas **nenhuma**
partição foi alterada: tudo usa APIs normais do Android e ADB.

## O que o modo dedicado faz

- **Launcher próprio:** um `activity-alias` `DedicatedHome` (categoria HOME), **desativado por
  padrão**. O app convencional continua igual em qualquer celular.
- **Inicia sozinho no boot** (é a tela inicial), volta após falhas recuperáveis e ignora Home/Voltar.
- **Tela cheia imersiva**, aparece sobre a tela de bloqueio sem senha e mantém a tela ligada.
- **Administração protegida:** segure o **logo por 3 s** (ou ⋮ > Administração) e digite o PIN
  (4–8 dígitos, PBKDF2 com salt, bloqueio crescente após 5 erros). No primeiro acesso você cria
  o PIN. Menu: Configurações do Android, Wi-Fi, brilho, diagnóstico e registros, reiniciar painel,
  abrir launcher original (temporário), ativar/desativar modo dedicado, alterar PIN.
- **Energia e tela:** brilho escolhido é lembrado; com o PC ausente e sem toque por 2 min o
  brilho cai para 6% (volta ao tocar ou quando o PC reconecta); proteção contra retenção de
  imagem (deslocamento de pixels) ligada por padrão no modo dedicado.
- **Bateria:** lê temperatura/saúde do hardware. ≥ 42 °C avisa; ≥ 47 °C ou saúde
  "superaquecida" reduz o brilho para o mínimo. Limite de carga **não** é simulado (veja
  [DEVICE-COMPATIBILITY](DEVICE-COMPATIBILITY.md)).
- **Reconexão:** com o PC ausente o painel recua de 1 s para até 4 s entre tentativas; o servidor
  2.4 recua de 5 s até 60 s entre relançamentos e não puxa mais o app para a frente a cada 10 s.

## Instalação (Windows, PowerShell)

```powershell
cd tools
.\Install-PCMonitorOS.ps1 -Apk ..\dist\PCMonitorOS-2.4.0\PCMonitorUSB.apk -ExpectedModel SM-J410G          # simulação
.\Install-PCMonitorOS.ps1 -Apk ..\dist\PCMonitorOS-2.4.0\PCMonitorUSB.apk -ExpectedModel SM-J410G -Apply   # executa
```

Opções: `-AllowReinstall` (quando a cópia instalada tem outra assinatura), `-ReduceAnimations`
(só reduz, nunca aumenta), `-DisableKeyguard` (só se não houver senha de tela).

Debloat em etapas (simulação por padrão, `-Apply` para executar, reinicie e teste entre etapas):

```powershell
.\debloat\Invoke-PCMonitorOSDebloat.ps1 -Stage 1 -ExpectedModel SM-J410G -Apply
.\debloat\Invoke-PCMonitorOSDebloat.ps1 -Stage 2 -ExpectedModel SM-J410G -Apply   # só sem chip
.\debloat\Invoke-PCMonitorOSDebloat.ps1 -Stage 3 -ExpectedModel SM-J410G -Apply   # só sem conta Google
```

Ativar/desativar o modo dedicado só pelo ADB (receiver protegido por `android.permission.DUMP`):

```powershell
adb shell am broadcast -f 0x20 -n com.pcmonitorusb/.os.ProvisionReceiver -a com.pcmonitorusb.action.ENABLE_DEDICATED
adb shell am broadcast -f 0x20 -n com.pcmonitorusb/.os.ProvisionReceiver -a com.pcmonitorusb.action.DISABLE_DEDICATED
```

Recuperação: [RECOVERY.md](RECOVERY.md).

## Assinatura do APK

O APK release é assinado com uma chave própria do PCMonitorOS guardada **fora do repositório**
em `%LOCALAPPDATA%\PCMonitorUSB\signing\` (`signing.properties` + `.jks`). O Gradle lê esse arquivo
(ou `PCMONITOR_SIGNING_PROPERTIES`). Sem ele, `assembleRelease` gera APK não assinado.
**Faça backup dessa pasta**: sem a chave, atualizações exigem desinstalar o app.

---

## English

PCMonitorOS is PCMonitorUSB's **dedicated mode**: it turns an old Android phone into a fixed PC
monitoring + control panel that boots straight into the panel, with no launcher, no system bars,
no account and no cloud. Android stays underneath, practically invisible.

**Architecture: approach A (stock Android, dedicated and trimmed).** No official AOSP/Lineage
build or working postmarketOS port exists for `j4corelte`, so a custom ROM or embedded Linux
would add brick risk and lose validated thermal/charging drivers without real benefits. No
partition is modified.

Features: disabled-by-default HOME `activity-alias` (conventional app unchanged), autostart at
boot, Home/Back ignored, immersive full screen over a non-secure keyguard, PIN-protected admin
panel (hold the logo 3 s; PBKDF2 PIN, escalating lockout), remembered brightness, idle dimming
when the PC is away, burn-in pixel shift, hardware battery temperature/health alerts (no fake
charge limit), reconnection backoff on both sides.

Install with `tools\Install-PCMonitorOS.ps1` (dry-run unless `-Apply`), debloat in stages with
`tools\debloat\Invoke-PCMonitorOSDebloat.ps1`, undo everything with
`tools\restore\Restore-PCMonitorOS.ps1`. See [RECOVERY.md](RECOVERY.md).
Release signing uses a PCMonitorOS key kept outside the repository in
`%LOCALAPPDATA%\PCMonitorUSB\signing\` — back it up.
