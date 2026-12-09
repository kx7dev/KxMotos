---
name: KxMotos — oficina UGUI
description: Extensão documentada do sistema visual incumbente de oficina.
colors:
  oficina: "rgb(100% 50% 8%)"
  acao-hud: "rgb(16% 62% 100%)"
  painel: "rgb(6% 8% 11% / 97%)"
  cartao: "rgb(8.5% 10% 13.5%)"
  controle: "rgb(5.5% 7% 9%)"
  variante: "rgb(8.5% 10.5% 13%)"
  variante-selecionada: "rgb(21% 15% 7%)"
  texto: "#ffffff"
  texto-escuro: "#000000"
  texto-secundario: "rgb(76% 81% 86%)"
  instalada: "rgb(30% 90% 53%)"
  selo-sucesso: "rgb(25% 90% 45%)"
  previa-fundo: "rgb(7.5% 9% 11%)"
typography:
  headline:
    fontFamily: "Rajdhani"
    fontSize: "46px"
    fontWeight: 700
  title:
    fontFamily: "Rajdhani"
    fontSize: "29px"
    fontWeight: 700
  variant:
    fontFamily: "Rajdhani"
    fontSize: "24px"
    fontWeight: 700
  body:
    fontFamily: "Rajdhani"
    fontSize: "20px"
    fontWeight: 600
  label:
    fontFamily: "Rajdhani"
    fontSize: "20px"
    fontWeight: 700
  state:
    fontFamily: "Rajdhani"
    fontSize: "15px"
    fontWeight: 600
spacing:
  opcoes-gap: "6px"
  cartoes-gap: "16px"
  cartao-padding: "20px"
components:
  button-install:
    backgroundColor: "{colors.oficina}"
    textColor: "{colors.texto-escuro}"
    width: "370px"
    height: "62px"
  button-secondary:
    backgroundColor: "{colors.controle}"
    textColor: "{colors.texto}"
    width: "370px"
    height: "47px"
  button-close:
    backgroundColor: "{colors.acao-hud}"
    textColor: "{colors.texto}"
    width: "222px"
    height: "48px"
  category:
    backgroundColor: "{colors.oficina}"
    textColor: "{colors.texto-escuro}"
    width: "222px"
    height: "67px"
  variant-selected:
    backgroundColor: "{colors.variante-selecionada}"
    textColor: "{colors.oficina}"
    width: "354px"
    height: "84px"
---

# Design System: KxMotos — oficina UGUI

## Overview

**Creative North Star: "Oficina de motos KxMotos incumbente"**

Extensão do sistema incumbente da KxMotos em Unity UGUI. A oficina combina Rajdhani, superfícies grafite, acento laranja/dourado e ícones Material Icons, preservados pela direção confirmada. A moto é o objeto de inspeção; controles e estados organizam a tarefa de comparar e instalar peças.

Este registro descreve a extensão entregue, sem estabelecer nova marca ou alegar aprovação de um comp. A linguagem qualitativa foi derivada do briefing já confirmado, sem nova entrevista. O modo da superfície é Operate; não é uma regra para todas as superfícies do jogo.

**Key Characteristics:**
- Rajdhani Bold e SemiBold com hierarquia compacta.
- Seleção laranja, instalação identificada em verde e por texto.
- Painel em paisagem com listas recortadas e prévia 3D manipulável.

## Colors

Os valores normativos acima transcrevem os canais de `UnityEngine.Color` como percentuais CSS, sem reinterpretar a aparência capturada após renderização.

### Primary

- **Laranja da oficina:** categorias ativas, opções selecionadas, texto de prévia pendente e confirmação de instalação; o caráter dourado vem da seleção sobre marrom escuro.

### Secondary

- **Azul de ação do HUD:** fechamento, herdado do HUD geral.
- **Verde de instalação:** estado instalado com rótulo e marca de confirmação. O selo de serviços usa o verde incumbente próprio, sem unificar os dois valores à força.

### Neutral

- **Grafite do painel e cartão:** separação do cenário, ficha e serviços.
- **Grafite dos controles e variantes:** organiza categorias e catálogo; marrom escuro identifica a variante selecionada.
- **Branco e cinza claro:** títulos e informações de suporte. Preto acompanha o preenchimento laranja nos controles de montagem.

**The Estado explícito Rule.** A cor acompanha o rótulo de estado; seleção e instalação são informações distintas.

## Typography

**Display Font:** Rajdhani Bold.
**Body Font:** Rajdhani SemiBold.
**Icon Font:** Material Icons, identidade incumbente explicitamente preservada.

### Hierarchy

Os tamanhos no frontmatter são unidades de referência UGUI, representadas como px para portabilidade; não são pixels físicos de um telefone. Cabeçalho usa headline; categoria usa title; nomes do catálogo usam variant. Descrição usa body; categoria usa label; estado da variante usa state. O nome detalhado da peça também aparece em Bold (32 unidades), e instruções de arraste em SemiBold (17–18). Não há progressão geométrica uniforme. `Txt` cria caixa com altura de 1,25 vezes o tamanho; isso é altura do RectTransform, não entrelinha. O fallback é recebido pelo inicializador, sem família visual homologada.

## Layout

Canvas ScaleWithScreenSize com referência (1920 × 1080) e Expand, em paisagem. Painel da oficina centralizado (1500 × 1000). O HUD usa área segura; o painel local é montado no canvas inteiro, portanto não há garantia adicional de área segura para a oficina.

Montagem: categorias à esquerda (222 × 67, passo vertical 76), visualizador central (785 × 510), catálogo à direita (370 × 484), variantes (354 × 84, passo 91). Listas usam RectMask2D e ScrollRect vertical Clamped; a rolagem é preservada ao reconstruir o painel. A descrição fica abaixo da moto e a confirmação abaixo do catálogo.

Pintura: lista à esquerda (450 × 580), prévia à direita (916 × 330), controles RGB e acabamento abaixo. Mecânica: ficha (430 × 660), serviços em duas colunas de cartões (485 × 196), com intervalo observado no frontmatter. Não há breakpoint por largura no fluxo; Expand conserva a composição nas proporções capturadas.

## Elevation & Depth

Superfícies usam contraste tonal, contorno translúcido e sobreposição sobre uma camada escura. Não há sombra estrutural de cartões extraída como token. A prévia 3D usa câmera própria, fundo grafite, luz principal quente e preenchimento frio; o piloto é ocultado apenas durante a renderização dessa câmera e restaurado depois.

O helper `Txt` carrega sombra preta de alfa 0,55 e deslocamento (1,5; −1,5). Este deslocamento duro é um defeito incumbente observado, não uma regra recomendada para novas superfícies.

## Shapes

Retângulos suavemente arredondados por sprites procedurais sliced, com círculos para ícones e amostras. `Caixa`/`Contorno` controlam o canto por multiplicador de pixels por unidade; botões passam canto 0,32 e cartões 0,3. Esses parâmetros não são raios CSS: nenhum token de raio em px foi inventado. O sprite base é gerado em 256 unidades com forma arredondada de parâmetro 34 e borda sliced 48.

## Components

### Buttons

Botões sólidos com Rajdhani Bold. A montagem usa ação laranja com texto preto, secundário grafite e fechamento azul. ColorTint multiplica a cor base: normal/selecionado (0,9), destacado (1), pressionado (0,65), desativado RGB (0,55) com alfa (0,55), transição (0,07 s). Não há tratamento separado de teclado com anel de foco no helper; o estado selecionado usa o mesmo multiplicador do normal.

### Chips

Selos de estado têm preenchimento da cor com alfa (0,16), contorno com alfa (0,6), largura do texto mais (28) e altura do tamanho da fonte mais (14). São indicadores, sem interação própria.

### Cards / Containers

Cartões de mecânica têm padding lateral recorrente (20), fundo grafite e contorno branco de alfa (0,07); instalação colore o contorno e acrescenta uma barra lateral (4). A lista de variantes separa nome, estado e marca de instalação; a área visível recorta itens durante a rolagem.

### Inputs / Fields

A pintura oferece amostras e sliders RGB, sem campo textual. Cada slider tem linha (48), área de interação (44), trilho (7) e alça circular (28), em unidades do canvas. Rótulo e número ficam nas extremidades da linha; acabamento usa opções exclusivas.

### Navigation

Três abas de oficina com opções exclusivas, altura (48), Rajdhani Bold (23) e intervalo opcoes-gap. Categorias de montagem mostram nome e peça instalada, distinguindo a seleção atual do catálogo. As abas e categorias cancelam a prévia de montagem pendente antes de mudar de contexto.

### Prévia de montagem

Arraste gira a moto, roda do mouse e botões +/− controlam zoom; FOCAR PEÇA alterna o enquadramento. A câmera tem FOV (34°), RenderTexture (1000 × 650) e zoom limitado entre (0,6 e 4,5). A luz é dedicada à inspeção. Esses parâmetros descrevem esse componente, não um padrão universal de câmera do jogo.

**The Inspeção local Rule.** A prévia permite comparar a peça; instalar confirma, cancelar ou fechar descarta a prévia de montagem.

O botão de instalar fica desativado quando a peça já está instalada. A ação secundária muda entre cancelar prévia e restaurar categoria. Pintura segue seu fluxo próprio de aplicação direta; não herda a transação de montagem por analogia.

## Do's and Don'ts

### Do:
- **Do** preservar Rajdhani e Material Icons do incumbente.
- **Do** distinguir INSTALADA, EM PRÉVIA e a ação INSTALAR PEÇA com texto.
- **Do** conservar arraste, rolagem e botões explícitos de zoom para mouse e toque.
- **Do** derivar alternativas e categorias do catálogo compatível da moto.

### Don't:
- **Don't** tratar uma peça em prévia como instalação confirmada.
- **Don't** aplicar o estado da câmera de inspeção ao piloto da câmera de jogo.
- **Don't** transformar valores isolados ou defeitos visuais em novos tokens globais.


Evidência: `HudMontagem.cs`, `HudPersonalizacao.cs`, `HudOficina.cs`, `HudNovo.cs`, `OficinaPreview.cs`; helpers em `Hud.cs`, painel em `HudLocais.cs` e CanvasScaler em `KxGame.cs`. Contexto: `PRODUCT.md` e `docs/superpowers/specs/2026-12-06-oficina-modular-design.md`. Capturas: `.impeccable/review/encerramento/oficina_montagem_0.png` a `5.png`, `oficina_montagem_telefone.png`, `oficina_previa.png` e `oficina_foco_peca.png`. Arquivos históricos `peca_*SA300` não fundamentam este registro. As capturas de telefone são proporção no PC; teste real em iPhone foi adiado. Este documento não registra aprovação da revisão de acabamento em andamento.

Não canonizado nem reparado: sombra dura do texto, baixo destaque entre neutros escuros e interferência residual do HUD nas capturas; são características ou limitações observadas que exigem avaliação própria, não tokens de identidade. Material Icons permanece por direção explícita do incumbente. PRODUCT.md não tem o schema atual da skill; eventual migração pertence a `init`, fora desta documentação.
