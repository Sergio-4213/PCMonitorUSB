# Relatório de desempenho / Performance report — 2026-12-15

Medições reais no SM-J410G e no PC do autor. Sem valores estimados.
Ruído: o Google Play Services varia dezenas de MB logo após o boot. As diferenças de RAM abaixo
estão dentro desse ruído e **não** devem ser lidas como ganho comprovado.

## Android — RAM (`dumpsys meminfo`, ~30–60 s após o boot)

| Momento | Used RAM | Free RAM | Processos (`ps -A`) |
|---|---|---|---|
| Inicial (antes de qualquer mudança, app 2.3.3) | 662 627 K | 254 141 K | — |
| Modo dedicado ativo, antes do debloat | 570 575 K | 298 364 K | 382 |
| Após etapa 1 | 600 950 K | 278 541 K | 383 |
| Após etapa 2 (com loop de crash IMS) | — | — | 388 |
| Após etapa 2 corrigida (IMS reativado) | 587 077 K / 563 814 K | 286 483 K / 285 018 K | — |
| Conta removida, antes da etapa 3 | 578 275 K | 259 863 K | — |
| **Após etapa 3 (GMS + GSF desativados)** | **507 598 K** | **336 807 K** | 388 |

Antes da etapa 3, o Google Play Services ocupava `gms` 85 MB + `gms.unstable` 20 MB (medido no mesmo
momento). Depois dela nenhum processo GMS roda; o único processo Google é `ext.services` (3 MB).
Ganho medido entre as duas leituras: **~71 MB de RAM usada a menos, ~77 MB a mais livres**.
Comparado ao estado inicial do aparelho (662 627 K usados): ~155 MB a menos.

## Painel (app)

| Métrica | Valor |
|---|---|
| PSS do painel 2.3.3 (antes) | 33 481 kB |
| PSS do painel 2.4.0 (dedicado) | 29 405 – 34 101 kB |
| CPU do painel (toybox `top`, 3 amostras de 5 s, conectado, 1 s de intervalo) | 5,8 % |
| Tamanho do APK | 132 362 B (2.3.3) → 144 988 B (2.4.0) |

## Tempos (PC ligado, cabo conectado)

| Cenário | Painel na tela | Dados ao vivo |
|---|---|---|
| Reinício do Android, modo dedicado, sem debloat | 25 s | ~41 s |
| Reinício após etapa 1 | 33 s | 38 s |
| Reinício após etapa 2 (IMS em loop) | 38 s | 43 s |
| Reinício após etapa 2 corrigida | 32 s | 37 s |
| Reinício após etapa 3 (sem GMS) | 32 s | 35 s |
| Perda do canal `adb reverse` (removido à força) | — | canal recriado em 10 s, dados em 15 s |

Os tempos "dados ao vivo" acima foram medidos com o **servidor 2.3.3** em execução; o 2.4.0 não
altera o tempo do primeiro lançamento.

## Windows

Servidor 2.3.3 em execução: 193 MB de working set, 118 s de CPU acumulados em ~50 min.
O 2.4.0 deixa de executar `pm path` + `am start` a cada ~10 s enquanto o painel responde
(agora só `adb reverse` a cada 30 s), o que reduz processos ADB criados. Não medido em execução
porque o servidor do usuário roda elevado e não foi substituído.

## Temperatura do celular

Bateria 35,1 °C (início) → 35,7 °C (fim), carregando a 100 %.
