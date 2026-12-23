# Millennium Desk 2.0 — proposta

Protótipo interativo: [`mocks/v2.html`](./mocks/v2.html) (abrir direto no navegador, em tela cheia, no
monitor de toque). Situação: **proposta, nada implementado**.

## A ideia

Hoje o Desk é uma grade fixa: a mesma tela na reunião, no trabalho e no vídeo. Na 2.0 a **cena vira a
tela inteira**. Um toque troca layout, áudio, Não perturbe e o que está tocando. O painel também
percebe o momento e oferece a cena certa.

## Escolhida: Cenas, com a barra nova

Protótipo: [`mocks/v2-cenas.html`](./mocks/v2-cenas.html). O Pedro escolheu a A em 23/12/2026 e pediu uma
barra mais útil, que também pudesse ser lateral. Ela substitui a "Régua" descrita abaixo.

- **Lugar**: embaixo (104 px), à esquerda ou à direita (168 px). À direita o layout espelha.
- **Fixos**: relógio, cenas, Pulso, voz e menu.
- **Três itens à escolha**: vídeo e música, tarefa de agora, volume, CPU e memória, dólar e libra.
- **Não repete a cena**: se o bloco já está na tela, o item sai da barra.
- **Gavetas**: tocar no volume abre o de cada fonte; tocar no vídeo troca de app. Nunca cobrem o vídeo.
- **Cinema**: a barra some e volta por uma aba na borda; sai de novo depois de 7 s.
- **Dia a dia**: embaixo, vídeo de 1500 × 844 e 10 sons; na lateral, 1352 × 760 e 24 sons.
- **Falta no código**: ler título e controlar tocar/pausar/próximo em cada app, e volume próprio do vídeo.

### Visual escolhido: Ambiente (23/12/2026)

O Pedro achou o visual de `v2-cenas.html` feio. [`mocks/v2-visual.html`](./mocks/v2-visual.html) mantém
estrutura e barra e troca a pele: painéis soltos, cor da cena só como acento, sons em cartaz com a onda.

- **Ambiente**: o fundo nasce das cores do vídeo. No app, pede capturar o vídeo em baixa resolução de
  tempos em tempos; medir o custo e ver o que os apps com DRM devolvem (pode vir preto).
- **Grafite**: neutro e contrastado, sem cor de fundo.
- **Claro**: para ambiente iluminado; serve de tema claro.

## Tecnologia recomendada (aguarda a prova da etapa 0)

**App nativo de Windows em C# com WinUI 3; WebView2 só para a Smart TV e o Shello.**

Teste neste PC em 23/12/2026 (API de DRM do navegador; ainda sem tocar um filme):

| | Electron 42 castlabs (hoje) | WebView2 159 |
| --- | --- | --- |
| Widevine por software | sim | sim |
| Widevine por hardware | não | não |
| PlayReady SL2000 | não | sim |
| PlayReady SL3000 (hardware) | não | sim |

- **WinUI 3 e não WPF**: no WPF, o controle que aceita camadas por cima do vídeo não toca conteúdo com DRM
  (documentação da Microsoft).
- **Interface nativa e não React num WebView2**: vídeo e painéis na mesma árvore visual, para a troca de cena
  mover tudo junto; e um processo de navegador a menos.
- **Integração no próprio processo**: áudio, sensores e microfone em uso, sem `desk-audio.exe` nem PowerShell.
- **Plano B**: mesmo app C#, com a interface em React num WebView2.

**Etapa 0, a prova** (antes de reescrever qualquer tela): janela WinUI 3 com Netflix, YouTube e Spotify,
painel arredondado por cima, troca de cena animada com vídeo tocando. Passa se: o filme toca com DRM por
hardware, a animação não engasga e o consumo fica abaixo do Desk atual na mesma situação. Também conferir:
título e controles pelo Windows (SMTC), cores do Ambiente com DRM, volume por app e toque.

**Resultado parcial da prova** (`prova-winui/`, 23/12/2026, monitor de toque, RTX 5070 Ti):

| Item | Resultado |
| --- | --- |
| Filme com PlayReady (SL3000 e SL2000) | **falhou nesta máquina**: a licença é aceita, mas a imagem trava nos primeiros quadros (visto pelo Pedro e medido). O "tempo avança" anotado antes era engano: eram pulos automáticos do player |
| Troca de cena com vídeo comum | 307 intervalos, mediana 16,7 ms, máximo 25 ms |
| Troca de cena com filme protegido | **não vale ainda**: a janela estava atrás do Desk; conferir a olho e medir de novo |
| Painel translúcido e cantos arredondados sobre o vídeo | funcionam com vídeo comum; com filme protegido, conferir a olho |
| Título, capa, pausar e tocar pelo Windows (SMTC) | funcionam com YouTube |
| Consumo, mesma tela simples e mesmo vídeo | WebView2: 0,10 núcleo e 396 MB; Electron: 0,13 núcleo e 434 MB. Indicativo: não foi conferido se as duas janelas estavam na frente |
| Conferido pelo Pedro | troca de cena com YouTube, painel sobre o vídeo e Spotify funcionam |
| Netflix, volume por app, Ambiente com DRM | faltam |

**Decisão do Pedro (23/12/2026):** filme e Netflix saem dos critérios por enquanto; a Smart TV da 2.0 começa com
YouTube e Spotify, que ele testou e funcionaram na prova.

**Investigação do PlayReady (23/12/2026).** Falha com filmes da Axinom e da Microsoft, em H.264 e HEVC, no
monitor de toque, no principal e no da AMD, com e sem recorte arredondado, e também em WebView2 de janela comum.
Não é, portanto, o WinUI nem o visual. Erros: `0x8004CD12` (monitor da AMD) e `0x8004B821` (filme da Microsoft).
O Windows informa `output-restricted` para HDCP 1.4. Com o serviço do Apollo parado, trava igual e o HDCP não muda
(o driver do monitor virtual continuou ativo, então só o serviço está descartado). Causa não confirmada; restam o
driver do monitor virtual, a build 26300 do Windows e o driver da NVIDIA. Widevine por software toca liso no mesmo WebView2, em 1080p.

O consumo quase empata: trocar de motor, sozinho, não deixa o Desk leve. O ganho provado é só a composição;
DRM por hardware ainda não é ganho. Quanto a interface nativa economiza só dá para saber com as telas reais.

Pendência do modo automático: a janela abre atrás do Desk em tela cheia (`na frente=False` no registro).

Repetir: `Prova.exe --auto drm pr3000`, `--auto anim clear`, `--auto smtc`; registro e capturas em
`%LOCALAPPDATA%\MillenniumDeskProva`.

**Migração**: o banco SQLite e os sons continuam; os logins da Smart TV precisam ser refeitos uma vez. O Desk
atual segue instalado até o novo cobrir o uso diário. As etapas abaixo valem, mas no app novo.

## Ajustes, modais e telas (23/12/2026)

Mock: [`mocks/v2-ajustes.html`](./mocks/v2-ajustes.html). Levantamento feito pela leitura de todo o código e por
capturas das telas atuais. Problemas que a 2.0 não herda:

- Em tela cheia a barra com Ajustes, Perfis e Editar grid some; só volta com F11 ou Esc.
- Tudo num modal de 720 px com rolagem e fundo borrado, sem ver o efeito da mudança.
- Clima e Cotações só se configuram dentro de Editar grid; "Configurar" de Sistema e Cenas abre vazio; Erros é inacessível.
- Excluir atalho, tarefa ou cidade não tem confirmação nem volta; excluir som apaga o arquivo.
- Colunas e linhas gravam a cada tecla e reorganizam os itens; nome da cena corta o espaço enquanto se digita.
- Aplicar cena com voz marcada tira a voz do mudo.
- Escolher a cidade ativa não tem efeito. Textos sem acento; alvos de 16 a 38 px.

Regras novas:

- **Sem modal.** O painel encolhe para o canto e continua vivo; os ajustes ocupam o resto. Botão de voz sempre à vista.
- **Tudo salva na hora e tem Desfazer.** Excluído fica 30 dias em Sistema. Só sair de conta pede confirmação.
- **Nove áreas**: Aparência e barra, Cenas, Sons, Áudio e voz, Vídeo e música, Clima e cotações, Atalhos, Claude e
  tarefas, Sistema. Segurar um bloco no painel abre o ajuste dele.
- **Perfis e Cenas viram uma coisa só**: blocos, áudio e Não perturbe de cada momento.
- **Mudar de cena nunca tira a voz do mudo.** Nome só salva ao sair do campo. Alvo mínimo de 56 px, texto de 15 px.
- **Saem**: cor de destaque livre, ícone de perfil, Diagnóstico, limpar sessão duplicado.
- **Módulo Tarefas fica inteiro** (decisão do Pedro em 23/12/2026: nenhum módulo se perde), com as 9 opções de lista. A cena Foco junta em abas o "Agora" (trabaia) e as Tarefas.

## Opções de interface

Alternar entre as cinco: [`mocks/v2-opcoes.html`](./mocks/v2-opcoes.html). O resto deste plano descreve a A.

| Opção | Ideia | Vídeo no estado padrão | Custo principal |
| --- | --- | --- | --- |
| A. Cenas | um toque troca tela, áudio e Não perturbe | 1500 × 844 | visual mais contido |
| B. Mesa | mesa de som: um fader por fonte | 1176 × 662 | densa; volume por webview |
| C. Linha do dia | o dia numa faixa arrastável | 1315 × 740 | precisa de agenda e de histórico com horários |
| D. Mural | o bloco tocado cresce, os outros resumem | 1088 × 612 | muita cor; blocos mudam de lugar |
| E. Palco | um assunto por vez, miniaturas ao lado | 1520 × 855 | menos informação ao mesmo tempo |

## O que o uso de hoje mostra (23/12/2026)

| Hoje | Na 2.0 |
| --- | --- |
| Sons ocupa 26% da tela e fica travado e esmaecido | 8 favoritos no dia a dia; os 48 inteiros na Reunião |
| Cenas existe, mas está oculto na grade | Cenas é a navegação, sempre visível |
| Perfis (layout) e Cenas (áudio) são coisas separadas; só há 1 perfil | Uma coisa só |
| Tarefas está oculto e não recebe nada desde setembro; o trabaia nasceu em 08/10 | Foco mostra a fila do trabaia |
| Mutar a voz exige o módulo Cenas ou Ctrl+Alt+M | Botão fixo na régua, vermelho quando mudo |
| Textos de 9 a 12 px numa tela vista de longe | Mínimo de 15 px |
| Hora repetida em cada cidade do Clima, nenhuma em destaque | Relógio grande e fixo |
| Vídeo com 1423 × 800 | Vídeo com 1500 × 844 |

## As peças

- **Régua** (88 px embaixo, perto da mão): hora, cenas, Pulso, voz, descanso e menu. A cor muda com a
  cena, então dá para saber de longe onde o painel está.
- **Pulso**: um aviso por vez, o mais importante, com o botão que resolve. Ordem: reunião, máquina no
  limite, Claude esperando. Na Reunião os avisos ficam guardados.
- **Cenas**
  - *Dia a dia*: vídeo, clima, Claude, sistema, cotações e sons favoritos.
  - *Reunião*: mute gigante, tempo, medidor do que a reunião ouve, todos os sons; o vídeo pausa.
  - *Foco*: a tarefa de agora com cronômetro, a fila e as sessões do Claude.
  - *Cinema*: só o vídeo, de borda a borda.
- **Descanso**: sem toque e sem nada tocando, vira relógio com o clima.
- **Nada cobre o vídeo.** Ele é uma view nativa, acima do React. Menus abrem ao lado e "Todos os sons"
  encolhe o vídeo em vez de escondê-lo.
- **Editar grid continua**, agora por cena.

## Viabilidade

- **Detectar reunião**: o Windows registra qual app está com o microfone aberto
  (`CapabilityAccessManager\ConsentStore\microphone`, `LastUsedTimeStop = 0`). Leitura conferida neste
  PC, mas sem reunião em curso. Falta testar numa chamada real, ignorar o próprio Desk e o ditado do
  Shello, e ver se uma aba do navegador é mesmo reunião.
- **Trabaia**: roda em `localhost:5290` e tem CLI que lê e grava sem o servidor. Falta escolher o caminho.
- **Claude**: o Desk segue só exibindo o Shello. Hoje ele recebe a contagem de sessões esperando; o nome
  do projeto no Pulso e a visão nova da cena nascem no repo do Shello.
- **Animação da troca**: mover a view nativa quadro a quadro pode engasgar. O plano é animar uma captura
  e pôr o vídeo no lugar no fim. É o maior risco visual, por isso é testado na etapa 1.
- **Código**: `App.tsx` tem 2.916 linhas e 65 `useState`; `styles.css`, 9.770 linhas. A casca nova nasce
  separada, em vez de crescer ali dentro.

## Etapas

Cada uma sai como versão usável.

1. **Casca**: extrair a casca do `App.tsx`, tokens de cor e texto, régua com relógio, voz e cenas; teste
   da troca com vídeo tocando.
2. **Cenas unificadas**: migrar perfil + cenas de áudio sem perder nada (backup do banco antes); Dia a
   dia, Reunião e Cinema; sons favoritos.
3. **Pulso e reunião automática**: primeiro sugerindo; entrar sozinho só como opção.
4. **Foco**: fila do trabaia e a visão nova no Shello.
5. **Descanso e acabamento**: tema claro, edição por cena, outras resoluções.

## Decisões do Pedro

1. A reunião detectada **sugere** a cena (recomendado) ou entra sozinha?
2. **Decidido:** os dois convivem. Foco mostra o trabaia e o módulo Tarefas continua completo.
3. As cenas são estas quatro? "Caixinha" vira a escolha Fone/Caixa dentro de cada cena ou continua cena?

## Fora do escopo

Celular, plugins de terceiros e automação da casa.

## Construção (23/12/2026)

App novo em `desk/` (C#, .NET 8, WinUI 3, WebView2). Dados em `%LOCALAPPDATA%\MillenniumDesk2`; o Desk 0.1 não é alterado.

- `Core/`: banco, ajustes com Desfazer, Excluídos (30 dias), cópia diária (14), importação do 0.1, cenas.
- `Ui/`: visuais Ambiente, Grafite e Claro; peças de toque.
- `Shell/`: janela, cenas animadas, barra, Ajustes, arrumar blocos, descanso, roteiro de teste.
- `Modules/`: Audio, Sounds, Media, Info (clima, cotações, sistema), Work (tarefas, trabaia, Claude, atalhos), Shell (Aparência, Cenas, Sistema).

Instalar ou atualizar: `powershell -ExecutionPolicy Bypass -File desk/instalar.ps1`.
Testar sem mexer no computador: `DESK_DATA=<pasta>` e `--roteiro "..."` (passos em `Shell/TestDriver.cs`).
Olhar uma cena nos Ajustes não aplica o som dela; só entrar aplica. Trocar de cena nunca abre o microfone.

### Estado em 23/12/2026, 19h

Instalado em `%LOCALAPPDATA%\Programs\Millennium Desk 2`, ao lado do 0.1. Verificado com roteiros (cliques simulados, efeitos externos simulados): todas as cenas, páginas, três visuais e três lugares da barra; 1.196 conferências da lógica de voz, 82 de sons, 39 de tarefas, atalhos e trabaia.

Falta provar no uso real, com o Pedro: toque com o dedo (segurar, arrastar), mudo e troca de rota no Windows, som saindo no cabo e no fone, login no YouTube e no Spotify, token do Shello, mover card no trabaia.
