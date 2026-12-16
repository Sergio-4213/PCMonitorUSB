# Relatório de debloat / Debloat report — SM-J410G (2026-12-15)

Método: `pm disable-user --user 0` (reversível), cada pacote validado individualmente, pacotes em
`tools/debloat/protected.txt` nunca são tocados, reinicialização e verificação entre etapas.
Registro de cada ação: `%LOCALAPPDATA%\PCMonitorUSB\pcmonitoros\actions.csv`.
Estado original salvo em `%LOCALAPPDATA%\PCMonitorUSB\backup\baseline-2026-12-15\`.

## Antes / Before

115 pacotes ativos, 46 já desativados por alguém antes deste trabalho (Play Store, WebView,
Facebook, Google Go apps, Deezer, câmera, galeria, etc.).

## Etapa 1 — aplicada / applied (23)

htmlviewer, wallpapercropper, wallpaperbackup, wallpaperchooser (Samsung), calllogbackup,
Google backuptransport, partnersetup, onetimeinitializer, speechservices, tts, configupdater,
Samsung account (`com.osp.app.signin`), svcagent, soagent (atualização OTA), wssyncmldm (FOTA),
spp.push, bcservice, preloadinstaller, ringtoneBR, safetyinformation,
`com.samsung.android.providers.context` (telemetria de uso), imslogger, epdgtestapp.

Resultado: boot e painel normais, sem crashes.

## Etapa 2 — aplicada parcialmente / partially applied (4)

Mantidos desativados: `com.android.stk`, `com.android.stk2` (SIM toolkit, aparelho sem chip),
`com.android.chrome`, `com.google.android.verifier`.

**Revertido:** a pilha IMS (`com.sec.imsservice`, `com.sec.ims`, `com.sec.epdg`, `com.sec.sve`,
`com.sec.unifiedwfc`, `com.samsung.advp.imssettings`). Com ela desativada, o serviço persistente
`com.sec.imsservice` entrou em loop de crash (NullPointerException em `EucModule`, 13 crashes em
~20 s). Reativada, o loop parou (0 crashes após novo boot). A lista da etapa 2 foi corrigida.

## Etapa 3 — aplicada / applied (2)

`com.google.android.gms` + `com.google.android.gsf`, depois que o dono removeu a conta Google em
Configurações > Contas (`dumpsys account`: `Accounts: 0`). O script recusa a etapa enquanto existir
uma conta `com.google` real (a lista de autenticadores não conta).

Resultado: reinício sem crashes (buffer de crash vazio após 2 min, nenhum `am_crash`), painel em 32 s,
dados em 35 s. Os pacotes Google de sistema restantes (`ext.services`, `ext.shared`, `webview`,
`packageinstaller`, `setupwizard`) ficaram ativos: são do sistema e não dependem do GMS.

## Preservados / Kept

Framework, System UI, Settings, instalador de pacotes, USB/MTP/ADB, Wi-Fi, telefonia base,
teclado Samsung (único teclado ativo), Device Care (`sm.go`), Knox Guard, SecProtect, SysScope,
modo de emergência, launcher Samsung (recuperação), setup wizards, managed provisioning.

## Depois / After

87 pacotes ativos, 74 desativados (28 desta sessão + 46 anteriores).
