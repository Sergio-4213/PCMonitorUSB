# Recuperação / Recovery

Nada nesta versão usa root, flash ou alteração de partição. Todas as mudanças são reversíveis.

## 1. Sair do modo dedicado no próprio aparelho

Segure o **logo do painel por 3 s** (ou ⋮ > Administração) → PIN →
**Desativar modo dedicado PCMonitorOS**. O launcher Samsung volta a ser a tela inicial.
"Abrir launcher original (temporário)" abre o launcher sem desativar o modo.

Esqueceu o PIN? Use a opção 2 (ADB). Reinstalar o app (`adb uninstall com.pcmonitorusb`) apaga o PIN.

## 2. Restaurar pelo PC (ADB)

```powershell
cd tools
.\restore\Restore-PCMonitorOS.ps1                       # simulação
.\restore\Restore-PCMonitorOS.ps1 -Apply                # reativa pacotes, configurações e desativa o modo dedicado
.\restore\Restore-PCMonitorOS.ps1 -Apply -BaselineDir "$env:LOCALAPPDATA\PCMonitorUSB\backup\baseline-2026-12-15"
```

Com `-BaselineDir`, também reativa qualquer pacote que estava ativo no estado salvo e hoje está
desativado. Só o modo dedicado, sem restaurar pacotes:

```powershell
adb shell am broadcast -f 0x20 -n com.pcmonitorusb/.os.ProvisionReceiver -a com.pcmonitorusb.action.DISABLE_DEDICATED
```

Um pacote isolado: `adb shell pm enable <pacote>`.

## 3. Se o painel não abrir e não houver launcher

O Android sempre mantém o launcher Samsung instalado (está na lista protegida). Pelo ADB:

```powershell
adb shell am start -n com.sec.android.app.launcher/com.android.launcher3.Launcher
```

## 4. APK

- Cópia original 2.4.0-preview retirada do celular: `%LOCALAPPDATA%\PCMonitorUSB\backup\`.
- Release oficial 2.3.3 (SHA-256 `741EA76B…D2B6CE1`): GitHub Releases.
- Instalar uma versão com outra assinatura exige `adb uninstall com.pcmonitorusb` antes.

## 5. Firmware de fábrica (último recurso)

Restaurar o firmware Samsung J410GUBS1AVK2 é feito pelo modo Download (Odin). Isso **apaga o
aparelho** e não é necessário para desfazer nada deste projeto. Obtenha o firmware somente de
fonte confiável e confira o modelo/região (J410G, CSC do Brasil) antes.

---

English: hold the logo 3 s → PIN → *Disable dedicated mode*, or run
`tools\restore\Restore-PCMonitorOS.ps1 -Apply`. No root or partition changes were made.
