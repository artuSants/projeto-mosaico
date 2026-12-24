# Changelog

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
