# ▦ Mosaico

Organizador modular de janelas para Windows. Você monta um canvas com espaços
modulares, arrasta qualquer coisa pra dentro deles e redimensiona cada espaço
arrastando as bordas.

![ícone](app.png)

## O que dá pra arrastar pra dentro

- **Janelas de outros programas** — arraste a janela (Chrome, Explorer, VS Code,
  o que for) pra cima do Mosaico e solte: ela encaixa no espaço e acompanha
  mover/redimensionar. Também dá pra encaixar pelo menu **Janelas abertas**.
  Arrastar a janela encaixada pra fora do Mosaico solta ela de volta, e o
  botão ⏏ no cabeçalho devolve ela pra posição original.
- **Arquivos** do Explorer (imagem vira prévia, o resto vira atalho com ícone —
  duplo clique abre).
- **Imagens** de qualquer lugar (arrastar do navegador, por exemplo).
- **Textos e links** — texto vira nota editável, link vira atalho clicável.

## Espaços modulares

- **+ Espaço** (ou `Ctrl+N`, ou duplo clique no fundo) cria um espaço em branco novo.
  Com um espaço selecionado, os botões **+** nas laterais criam um espaço novo
  daquele lado, ocupando o que sobra naquela direção (só aparecem se couber).
  O menu superior recolhe sozinho para uma tirinha e expande ao aproximar o
  mouse do topo (botão **Fixar menu** mantém ele visível). Espaço vazio
  arrasta por qualquer parte dele.
- Arraste o **cabeçalho** pra mover, arraste **qualquer borda ou canto** pra
  redimensionar (com encaixe em grade de 8px).
- **Layouts** organiza tudo em 2/3 colunas, grade 2×2 ou empilhado e ativa o
  **Modo Layout**: espaços novos entram no ajuste automático e arrastar a
  divisória entre dois espaços move os dois lados juntos. No **Modo Livre**
  (botão na barra ou item no menu Layouts), os espaços se sobrepõem à vontade.
- Duplo clique numa nota edita; duplo clique no cabeçalho renomeia;
  `Delete` apaga o espaço selecionado; `F2` renomeia;
  `F11` alterna tela cheia sem barras (sai com `Esc`).
- O layout é salvo automaticamente em `%AppData%\Mosaico\layout.txt` e
  restaurado ao abrir — inclusive reencaixando janelas com o mesmo título
  que estiverem abertas.

## Como a janela encaixada funciona (e por que é leve)

O Mosaico **não engole** a janela do outro programa (isso quebra Chrome e
apps modernos). A janela continua sendo a janela real do programa; o Mosaico
só a posiciona sobre o espaço, faz ela acompanhar o layout e minimiza junto.
Sem Electron, sem framework pesado: é WinForms nativo num único `.exe` de
~40 KB, sem polling — a captura usa o hook de eventos do próprio Windows.

## Atualizações automáticas

Ao abrir, o Mosaico consulta a release mais nova no GitHub e, se houver
versão nova, pergunta se quer baixar. Confirmando, ele baixa o `Mosaico.exe`
da release, se substitui e reabre já atualizado — salvando o layout e
soltando as janelas encaixadas antes, pra reencaixar tudo ao voltar.
O botão **🔄 Atualizações** verifica na hora, quando você quiser.

## Rodar / compilar

Dê dois cliques em **`compilar-e-abrir.bat`** — ele compila com o `csc.exe`
que já vem no Windows 10/11 e abre o `Mosaico.exe`. Não precisa instalar nada.

## Versões

Começa em **0.0.1** e evolui na faixa 0.x; **1.0.0** é o lançamento final.
Histórico no [CHANGELOG.md](CHANGELOG.md). Releases são geradas automaticamente pelo GitHub Actions
a cada versão nova que entra na `main`.
