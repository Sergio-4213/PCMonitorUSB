# Changelog

## 2.5.0 — Mídia e Stream Deck

Servidor e APK precisam estar na mesma versão principal (2.5). O APK 2.5 continua funcionando com
servidores 2.4 (a aba MÍDIA mostra "atualize o PC" e o deck usa os botões antigos).

### Novo / New
- **Aba MÍDIA:** mostra o que está tocando no PC (Spotify, navegador, VLC… — qualquer app que use o
  controle de mídia do Windows): capa, título, artista, álbum, app, progresso, anterior / tocar-pausar /
  próxima, mudo e volume geral do Windows com controle deslizante. Sem nada tocando, mostra `--` e uma dica.
- **Aba DECK (Stream Deck caseiro):** grade de botões com ícones, até 8 páginas (deslizar para os lados),
  grades 3×2 a 6×3. **EDITAR** permite tocar em qualquer posição para escolher a ação, o nome, o ícone
  (32 ícones vetoriais) e a cor, mover entre posições/páginas, adicionar/remover páginas e voltar ao padrão.
  A organização fica salva no celular; enquanto não for editada, acompanha os botões ativos no PC.
- **Botões personalizados (PC):** 12 vagas (antes 4), cada uma com ícone; botão **Escolher programa…** para
  apontar um .exe/.lnk sem digitar o caminho. Novas ações prontas: Captura de tela, Explorador de arquivos,
  Calculadora, Visão de tarefas, Bloquear PC, Configurações do Windows.
- API (com token): `GET /api/media`, `GET /api/media/art`, `POST /api/media/control`
  (lista fixa: play_pause, next, previous) e `POST /api/media/volume` (0–100 / mudo).

### Melhorado / Improved
- Fontes: números com dígitos tabulares (não "pulam" ao atualizar), títulos condensados, relógio sem monoespaçada.
- Barra de abas com três modos; a aba escolhida é lembrada.

### Segurança / Security
- O celular continua enviando só identificadores de botões cadastrados no PC; caminhos, sites e atalhos
  ficam no computador. Controle de mídia é uma lista fixa; volume validado (0–100) e com limite de frequência.

### Técnico
- Servidor alvo `net8.0-windows10.0.19041.0` (Windows 10 1809+) para usar `Windows.Media.Control`.
- Testes do servidor: 18/18 (inclui mídia e volume no PC real). Android: versionCode 18 / 2.5.0, lint sem erros.

## 2.4.2

- **Corrigido:** no modo dedicado, cada `am start` do servidor criava uma segunda instância do painel
  (pilha de apps, além da HOME), com polling duplicado, e tirava o usuário das Configurações a cada ~10 s.
  Agora o token é entregue em memória à instância HOME viva (`PanelSession`); só se ela não existir a
  tela inicial é aberta. Atualização por cima, sem desinstalar (mesma chave de assinatura).

## 2.4.0 — PCMonitorOS (branch `feature/pcmonitoros`)

### Corrigido / Fixed
- **Painel desconectado para sempre com APK de outra versão.** Um APK 2.4.0-preview não publicado
  não autenticava no servidor 2.3.3 e o servidor relançava o app a cada ~5 s indefinidamente.
  O servidor agora lê o `versionName` instalado, avisa quando major.minor diferem (ou é preview)
  e mostra a causa no status.
- O servidor executava `pm path` + `am start` a cada ~10 s **mesmo com o painel conectado**,
  trazendo o app para a frente no modo convencional. Agora só renova o `adb reverse` (30 s).
- Relançamento sem resposta usa backoff 5 s → 60 s; zera ao reconectar o cabo ou o painel responder.

### Novo / Added
- Modo dedicado **PCMonitorOS**: launcher HOME opcional (activity-alias desativado por padrão),
  boot direto no painel, Voltar/Home ignorados, exibição sobre tela de bloqueio sem senha.
- Administração por PIN (logo 3 s ou ⋮): Configurações, Wi-Fi, brilho, diagnóstico/registros,
  reiniciar painel, launcher original, ativar/desativar modo dedicado, alterar PIN.
- `ProvisionReceiver` protegido por `android.permission.DUMP` para alternar o modo via ADB.
- Monitor de bateria (temperatura/saúde reais), alerta ≥ 42 °C, brilho mínimo ≥ 47 °C.
- Brilho persistido, redução após 2 min de ociosidade com o PC ausente, proteção de pixel
  ligada por padrão no modo dedicado.
- Backoff de polling no Android quando o PC está ausente (1 s → até 4 s).
- Registro de eventos em memória (sem gravação em flash).
- Scripts: `tools/Install-PCMonitorOS.ps1`, `tools/debloat/*`, `tools/restore/*` (simulação por
  padrão, seleção segura de dispositivo, registro de ações, lista de pacotes protegidos).
- Assinatura release lida de arquivo fora do repositório.
- Teste automatizado de versão de APK e backoff (15/15 testes).
- Documentação: PCMONITOROS, DEVICE-COMPATIBILITY, DEBLOAT-REPORT, RECOVERY, PERFORMANCE-REPORT.
