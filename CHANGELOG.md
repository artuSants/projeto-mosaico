# Changelog

## 0.6.1 — 2026-12-24

- Tema escuro em escala de cinza com 3 tons: fundo bem escuro, um tom
  médio para superfícies/hover e um tom mais claro só para as bordas.
- Menus expandidos com cantos arredondados e itens com respiro.
- Bordas dos espaços mais finas/suaves e cantos mais arredondados.

## 0.6.0 — 2026-12-24

- Sem scroll/tela infinita por enquanto: o canvas é a área visível da
  janela, sem barra de rolagem, e os espaços ficam presos dentro dela
  ao mover, redimensionar e ao diminuir a janela.
- Botões + nas laterais do espaço selecionado: clicar cria um espaço
  novo daquele lado, ocupando o espaço que sobra naquela direção. O +
  só aparece se sobrarem pelo menos 240px (lados) ou 180px (cima/baixo);
  encostado na borda da tela, o + daquele lado some. No modo layout o +
  sempre aparece e a grade se redistribui.

## 0.5.0 — 2026-12-24

- Indicador de encaixe: ao arrastar uma janela de outro programa sobre o
  Mosaico, o espaço alvo (o que está sob o mouse) acende com borda grossa,
  véu azul e "Solte para encaixar aqui".
- O alvo do encaixe agora é onde está o mouse ao soltar, não o centro da
  janela — janela grande (ex.: WhatsApp) encaixa onde você mirou.
- Janela maximizada não é mais recusada: é restaurada e encaixada.
- Se o encaixe for recusado, a barra de status diz o motivo.

## 0.4.1 — 2026-12-24

- Nova paleta azul: #A7C4FC, #ADB7C9, #6F7C96, #364563 e #111D33.
- Correção da borda esquerda/topo: arrastar por ela agora move aquela
  borda de verdade (antes quem mexia era a borda oposta). No modo layout,
  a divisória funciona agarrando pelos dois lados.
- Correção do rastro/artefatos de borda ao arrastar e ao ajustar a
  divisória: a repintura agora é síncrona a cada passo do arrasto.
- Menus sem borda/margem branca: renderer escuro na paleta do app.

## 0.4.0 — 2026-12-24

- Modo Layout de verdade: aplicar um layout (2/3 colunas, grade 2×2,
  empilhado) ativa o modo, e adicionar/remover espaços reajusta a grade
  automaticamente. Botão "Modo: Livre/Layout" na barra alterna; no modo
  livre os espaços se sobrepõem normalmente.
- Divisória compartilhada no modo layout: arrastar a borda entre dois
  espaços move os dois lados juntos, agarrando por qualquer lado, igual
  ao ajuste de janelas do Windows. Arrastar um espaço sobre outro troca
  os dois de lugar. Modo, colunas e proporções ficam salvos.
- Correção do rastro de borda sobre a tela vizinha ao arrastar um espaço
  por cima de outro.

## 0.3.0 — 2026-12-24

- Menu superior recolhível: recolhe para uma tirinha de 4px e expande ao
  aproximar o mouse do topo da janela, devolvendo a tela toda aos espaços.
  Botão "Fixar menu" mantém ele sempre visível (preferência salva).
- Espaço vazio pode ser arrastado por qualquer parte dele, não só pelo
  cabeçalho.
- Trava de segurança: o cabeçalho de um espaço nunca fica escondido acima
  da área visível do canvas.
- Correção: a compensação da borda invisível agora tem limite, para o
  Chrome não subir por cima do cabeçalho do espaço.

## 0.2.1 — 2026-12-24

- Correção do rastro de borda ao arrastar/redimensionar um espaço: a área
  antiga e a nova são repintadas a cada passo do arrasto e a grade do
  canvas só pinta a região visível.

## 0.2.0 — 2026-12-24

- Janelas encaixadas sem quebra: compensa a borda invisível do Windows
  (o retângulo visível preenche o espaço exato), DPI por monitor para
  escalas de tela, e o espaço cresce sozinho até o tamanho mínimo do app
  em vez de a janela vazar pra fora.
- Visual minimalista para aproveitar o monitor: barra superior fina estilo
  VS Code (só texto), cabeçalho dos espaços de 24px, divisões e vãos mínimos
  (2–4px), app abrindo maximizado e F11 para tela cheia sem barras.
- Correção: arrastar sobre vários espaços não marca mais todos como
  selecionados; canvas com double buffering (sem rastro ao mover).

## 0.1.0 — 2026-12-24

- Atualizações automáticas: ao abrir, o app verifica a release mais nova no
  GitHub e pergunta se quer baixar; confirmando, baixa o `Mosaico.exe`,
  se substitui e reabre já atualizado (salvando o layout e soltando as
  janelas encaixadas antes, pra reencaixar ao voltar).
- Botão 🔄 Atualizações na barra superior para verificar manualmente.
- Workflow de release automático: cada versão nova na `main` gera a
  release com o `Mosaico.exe` compilado.

## 0.0.1 — 2026-12-24

Primeira versão do Mosaico, organizador modular de janelas:

- Canvas com espaços modulares: adicionar espaços em branco novos
  (botão, `Ctrl+N` ou duplo clique no fundo), mover pelo cabeçalho e
  redimensionar arrastando qualquer borda/canto, com encaixe em grade.
- Arrastar pra dentro: janelas de outros programas (soltando sobre o
  Mosaico ou pelo menu Janelas abertas), arquivos, imagens, textos e links.
- Janela encaixada acompanha mover/redimensionar do espaço e do Mosaico,
  minimiza junto, solta ao arrastar pra fora e volta à posição original
  pelo botão ⏏ ou ao fechar o app.
- Layouts prontos (2/3 colunas, grade 2×2, empilhado, maximizar selecionado).
- Layout salvo/restaurado automaticamente, com reencaixe de janelas pelo título.
- Tema escuro dourado/ciano, ícone próprio, exe nativo leve (~40 KB).
