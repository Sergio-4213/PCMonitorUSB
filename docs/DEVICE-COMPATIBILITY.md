# Compatibilidade do dispositivo / Device compatibility

Dados lidos por ADB em 2026-12-15 / Read over ADB on 2026-12-15.

| Item | Valor / Value |
|---|---|
| Fabricante / Manufacturer | Samsung |
| Modelo / Model | SM-J410G (Galaxy J4 Core) |
| Codinome / Codename | `j4corelte` (product `j4corelteub`) |
| Android | 8.1.0 Go edition (API 27, `ro.config.low_ram=true`) |
| Firmware | J410GUBS1AVK2 · patch de segurança 2020-12-01 |
| SoC / ABI | Qualcomm msm8937 (Snapdragon 425/430 class) · `armeabi-v7a` (32-bit) |
| RAM | 879 056 kB (~860 MB) — Android classifica como "low" |
| Armazenamento / Storage | 12 GB em `/data`, 10 GB livres |
| Tela / Display | 720×1480, 320 dpi, LCD TFT (sem risco de burn-in OLED; retenção leve possível) |
| Bootloader | **Já desbloqueado** antes deste trabalho (`ro.boot.flash.locked=0`, verified boot `orange`, `sys.oem_unlock_allowed=1`) |
| Fastboot | Não: Samsung usa modo Download (Odin/Heimdall) |
| Bateria / Battery | 100 %, 35–36 °C, saúde "good", carregando por USB |
| SIM | Ausente / absent |
| Conta / Account | 1 conta `com.google` (precisa ser removida pelo dono para a etapa 3) |
| Tela de bloqueio / Keyguard | Desativada, sem senha |

## Limite de carga / Charge limit

O kernel expõe `/sys/class/power_supply/battery/store_mode` e `batt_slate_mode`, que limitam a
carga (~70 %) em aparelhos Samsung, mas **só podem ser escritos com root**. Como o projeto não usa
root, o limite **não foi implementado nem simulado**. O painel monitora temperatura/saúde e
reduz o brilho se a bateria esquentar.

The kernel exposes `store_mode`/`batt_slate_mode`, but they need root to write; the charge limit
is therefore not implemented (and never faked).

## Device Owner / Lock Task

`dpm set-device-owner` exige que o aparelho não tenha contas. Com a conta Google presente, o Lock
Task Mode completo não pode ser provisionado. O modo dedicado usa HOME + imersivo + Voltar
bloqueado, que atende ao uso sem root. Depois de remover a conta, é possível provisionar Device
Owner (ver RECOVERY.md antes, pois Device Owner só sai com reset ou pelo próprio app).

## ROM / Linux

Sem LineageOS/AOSP oficial e sem port funcional do postmarketOS para `samsung-j4corelte`.
Não recomendado.
