# Prompt para continuar a reformulação da iluminação das motos (nova sessão)

Cole isto numa nova sessão do Claude Code aberta em `C:\Users\kx\Downloads\Jogo Motos 2\KxMotos`.

---

Continue a reformulação completa da iluminação (faróis, DRL/posição, setas, lanternas, luz de freio, placa) de TODAS
as motos do KxMotos. O pedido original, que continua valendo integralmente, está em
`docs/iluminacao/PROMPT_ORIGINAL.md` — leia-o primeiro. Abaixo está tudo o que já foi feito e conferido na sessão
anterior, para você NÃO repetir o trabalho de levantamento e pesquisa.

## 1. Contexto do projeto (importante)

- Unity 6000.6.12f1, URP 17 (Forward+), PC e iOS. O editor do kx fica ABERTO no projeto: nunca rode Play/batch no
  projeto aberto. Teste sempre na cópia de QA `C:\Users\kx\AppData\Local\Temp\KxMotos-Painel-QA` (já existe, com
  Library pronta). Para levar o código do projeto para a QA use
  `sh C:/Users/kx/AppData/Local/Temp/claude/s/962641124895/scratchpad/sync.sh` (copia Scripts, Editor, Art/Paineis e
  Resources/PainelOLED sem apagar nada; se ele não existir mais, recrie: `cp -ru` de cada pasta). Pastas novas (ex.
  Art/Iluminacao, Resources/Optica) precisam ser adicionadas ao script.
- Comando de lote: `"/c/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Unity.exe" -batchmode -projectPath <QA>
  -executeMethod <Classe.Metodo> -logFile <QA>/Logs/x.log` (rodar em segundo plano; demora 3–15 min).
- Motos ativas (tipoModelo): 0 Yamaha XJ6F, 3 Honda CB500X, 4 Honda Twister 300, 5 BMW S1000RR,
  6 MV Agusta Brutale 1000 Serie Oro, 7 Honda Africa Twin CRF1100L, 8 Ducati Streetfighter V4 S.
- Branch `favela-mineradora-terreno`, árvore de trabalho com MUITAS alterações não commitadas de outras sessões.
  Nada desta tarefa foi commitado. Não commitar sem o kx pedir.
- PlayerPrefs da QA são os MESMOS do projeto do kx: as ferramentas guardam e devolvem as chaves
  (`KxFotoPrimeiraPessoa.GuardarPrefs/DevolverPrefs(arquivo)`, lista em `ChavesPrefs`). Use isso em toda ferramenta nova.
- Clima: o jogo NÃO tem chuva. Só neblina liga/desliga (`RenderSettings.fog`, menu Gráficos). Chuva/piso molhado
  não podem ser testados — registrar isso no relatório.

## 2. O que já existe e deve ser integrado (feito antes, painel OLED — sessão anterior)

- `Scripts/KxMotoEletronica.cs`: setas (teclas vírgula/ponto, as duas = alerta, piscam a 1,5 Hz, propriedades
  `PiscaEsq/PiscaDir/Seta`), farol alto (tecla L, `FarolAlto`, estático `FarolAltoLocal`), modos de pilotagem (B),
  temperatura, hodômetro, ignição (`TempoLigado`, `Energia`). Pedidos dos botões do iPhone: `KxMotoEletronica.Pedir(cmd)`
  (-1 esq, 1 dir, 2 alerta, 3 farol alto, 4 modo). O cancelamento automático hoje é igual para todas as motos —
  PRECISA virar por moto (ver pesquisa: XJ6F, CB500X e Twister NÃO cancelam sozinhas; BMW/Ducati/Africa cancelam com
  regras próprias).
- `Scripts/KxPainelOLED.cs` + shader `Art/Paineis/OLED/Shader/KxPainelOLED.shader`: painéis OLED que já mostram setas,
  farol alto e ABS a partir da KxMotoEletronica (sincronizar as luzes reais com essas mesmas propriedades).
- `Scripts/MotoSinaisPainel.cs`: `AbsAtuando`, `CorteInjecao`, `RazaoTracao` (use `AbsAtuando`/freios para luz de freio
  de emergência).
- `HudNovo.cs`: botões ◀ ▶ ALTO MODO no velocímetro (iPhone). Falta o lampejador (passing).
- `KxCicloDia.cs` → `AtualizarFarol`: hoje existe UMA luz spot de farol, só da moto local, com variação de alto/baixo.
  Deve ser substituída pelo sistema novo (por moto, com cookie).
- `MotoVisual.cs` → `ApplyModelMaterials` / `ApplyRealMaterials`: hoje farol, setas e lanterna são só materiais
  `Emissive("Farol"/"Pisca"/"Lanterna")` chapados (é exatamente o que o kx reclamou). As fichas (`MotoModelos.cs`,
  `MotoNovas.cs`) têm `Farol/Lanterna/Pisca` (materiais) e `FarolPecas/LanternaPecas/PiscaPecas` (renderers).
- Rede (`KxOnline.cs`): o pacote só leva `headlight` (bit 0 de `extra`). Precisa levar setas, alerta, alto, freio,
  freio de emergência, DRL (aumentar versão do pacote).
- Peças substituíveis (`MotoMontagem.cs`, `MotoPecasSlots.cs`): slots Frente/Rabeta/Placa/Retrovisores. Para a Twister
  (tipo 4) existem frentes alternativas com farol próprio: `frente_bolinha`, `frente_hornet`, `frente_titan160`,
  `frente_spedy` (Resources/Pecas/Modelos). Para as demais: variantes "original", "compacta" e "nenhuma". Os renderers
  visíveis dessas motos se chamam `Original_Frente`/`Original_Rabeta` (cópias criadas pelo sistema de peças; os
  `Object_xx` originais ficam desligados). Luz deve sumir com "nenhuma" e acompanhar a peça escolhida.
- URP: cookies de luz habilitados nos dois RP assets (`Assets/Settings/PC_RPAsset.asset` e `Mobile_RPAsset.asset`,
  `m_SupportsLightCookies: 1`). Bloom: limiar 1,0, intensidade 0,55 (RenderSetup.cs), ACES; no celular não há pós.

## 3. Pesquisa já feita (NÃO refazer)

Resumo completo com fontes em `ArtSources/Iluminacao/referencias.md`. Principais decisões:
- XJ6F: farol halógeno único 60/55 W (H4, refletor), posição 5 W no farol, setas de lâmpada 10 W sem cancelamento,
  lanterna de lâmpada 5/21 W, placa 5 W, farol acende com o motor, lampejador.
- CB500X: farol LED (baixo 4,8 W / alto 12 W), posição LED, setas LED sem cancelamento, alerta, sinal de parada de
  emergência (≥50 km/h, setas piscam rápido), lanterna LED, placa lâmpada 5 W.
- Twister 300 (2023): tudo LED, lente cristal, setas dianteiras semiacesas como posição, sem cancelamento, alerta,
  lanterna LED oval.
- S1000RR (2019-22): LED sem refletores, alto+baixo no mesmo elemento; luzes laterais com a ignição, baixo com o motor;
  setas dianteiras NOS RETROVISORES (no jogo o `Retrovisores.001` está desligado → sem retrovisor, sem seta dianteira);
  lanterna/freio INTEGRADOS às setas traseiras (assinatura em C); a peça vermelha central do modelo deve virar
  refletor passivo (catadióptrico); luz de freio de emergência pisca >50 km/h e alerta <15 km/h; cancelamento "conforto".
- Brutale 2020: Full LED com miolo em "X" (o modelo tem o X), DRL dianteiro e traseiro, cornering lights pela
  inclinação (IMU). Setas/lanterna não confirmadas: seguir a geometria do modelo (lanterna com setas integradas).
- Africa Twin (2020-23): duplo LED + DRL automático (dia DRL; noite farol baixo e DRL vira posição); setas LED com
  cancelamento por velocidade das rodas; parada de emergência (alerta). Cornering só na Adventure Sports — conferir na
  geometria qual versão é (provavelmente a standard → sem cornering).
- Streetfighter V4 S: 2 LEDs baixo + 2 LEDs alto (Osram Oslon), DRL/posição em "V" (2 Nichia), DRL auto (dia DRL sem
  baixo, noite baixo sem DRL), setas dianteiras 15 LEDs, cancelam >20 km/h ou 200–2000 m; lanterna 18 LEDs posição +
  18 freio; placa 3 LEDs.
- Pisca 1,5 Hz (ECE R6); lâmpada acende ~50 ms/apaga ~100 ms; LED instantâneo. Nenhuma moto tem seta sequencial nem
  animação de boas-vindas nas luzes externas (não inventar).

## 4. Levantamento já feito (NÃO refazer)

Ferramenta `Editor/KxIluminacaoLevantar.cs` (batch; `-kxIlhas` para as ilhas). Resultados copiados para
`ArtSources/Iluminacao/levantamento/`:
- `motoNN_pecas.csv`: todas as peças/submalhas/materiais/texturas com posição e tamanho no LeanPivot.
- `motoNN_mapa_legenda.csv` + fotos `motoNN_orto_frente/tras_dia|mapa.png` (vistas ortográficas sem piloto,
  x de -350 a 350 mm, y de 450 a 1350 mm, 2 px/mm; a de frente está espelhada — o `_x` corrige; grade com
  `ArtSources/Iluminacao/grade_orto.py`).
- `motoNN_ilhas.csv` + `motoNN_ilhas_tri.csv` + `ilhasNN.jpg` (desenho numerado em mm, frente à esquerda e traseira
  à direita, via `ArtSources/Iluminacao/desenhar_ilhas.py`): cada ilha = pedaço ligado de um material de luz, com
  centro, tamanho e normal em mm do LeanPivot.

Lentes identificadas (use estas para as superfícies ópticas):
- XJ6F (0): `Frente` sub1 `VidroFarol` = farol (ilha 1, 273×241 mm, centro y 845) + setas dianteiras (ilhas 2/3,
  x ±221, y 959); `Chassis` sub2 `VidroFarol` = lente da lanterna (124×79, z -862). `ParaBarro` sub1 VidroFarol tem 0
  triângulos; setas traseiras e luz de placa estão na textura XJ6 do ParaBarro (localizar por caixa).
- CB500X (3): farol = lente `Object_257 GlassFarol` (219×160) cobrindo `Object_175 Farol` e 4 módulos `Object_259`;
  setas dianteiras = `Object_71 GlassPiscaAlerta.001` (x ±207, y 1034) sobre `Object_73 Pisca`; lanterna = lente
  `Object_261 GlassFarol` (131×58, z -940) sobre `Object_180 Lanterna` (LEDs individuais modelados) e
  `Object_205 Stoplight_M`; setas traseiras = `Object_80 GlassPiscaAlerta` sobre `Object_82 Pisca`. Placa
  `Object_211` (alta, tapa a lanterna vista de trás reta).
- Twister (4): farol `Object_449 Farol` (ilhas 104–110) sob a lente `Object_495 translucido_incolor`
  (192×158); setas dianteiras `Object_445 translucido_incolor` (x ±125, y 973) sobre `Object_441 Farol` +
  `Object_447 Pisca` (o 441 é a parte de posição — Honda: setas dianteiras semiacesas); lanterna `Object_500 Lanterna`
  (116×53) + `Object_502 fundo_farol`; setas traseiras `Object_458 translucido_incolor` (x ±133, y 734) sobre
  `Object_460 Pisca`.
- S1000RR (5): faróis = `Chassi` sub7 `Vidro`, ilhas 8/9 (x ±128, y 794, normal 48° para o lado) e lentes menores
  6/7 (x ±153, y 721); o mesmo submaterial tem vidros em z<0 (ilhas 1,2,4,5) que devem ficar como vidro comum.
  Traseira = `parabarro` sub1 `LuzDeFreio` (textura FAROIS PANEIS): ilhas 12/13 (x ±125, y 931 = cápsulas
  seta+lanterna) e 14 (centro, 92×26, y 912 = refletor passivo). Placa `parabarro` sub2.
- Brutale (6): farol = lente `Original_Frente glass_b` (226×217, centro (0,848,601)) sobre `Farol` (Object_82 redondo,
  170/172 = braços do X) e peças texturizadas `Object_106/130`; setas dianteiras = `Object_242 glass_b` (x ±263,
  y 716) sobre `Object_174/176`; traseira = lente única `Original_Rabeta glass_b` (367×98, z -644) cobrindo
  `Lanterna` (ilhas 7–24) e `Pisca` (46–51) integrados.
- Africa Twin (7): faróis no atlas `FAROIS` (textura "farol"): `frente` sub2 ilha 6 (318×119, y 1068) com a lente
  `VIDRO FAROL/lente` (ilha 7) por cima; setas dianteiras `Plano.003` sub1 (x ±279, y 1197); traseira `ParaBarro` sub1:
  ilha 0 (centro, lanterna, y 900) e 1/2 (setas, x ±164, y 913); `Chassis` sub7 ilha 3 (y 984, z -979).
- Ducati (8): farol = lente `Original_Frente glass_500ox` (284×98, centro (2,765,699)) sobre `Farol`
  (V de DRL = ilha 17, módulos LED = ilhas 23/25 em x ±72); setas dianteiras = ilhas 13/14 de `Object_70 glass_500ox`
  (x ±240, y 909) — o MESMO submaterial também é o vidro do painel (ilhas 12/15): usar sobreposição só das ilhas
  13/14; traseira = `Original_Rabeta glass_500ox` (257×144) sobre `Lanterna` e `Pisca` (36/38/130/132).

Estado atual visto nas fotos: faróis da CB500X/Twister/Brutale são superfícies brancas chapadas; XJ6/BMW/Africa têm o
farol pintado na textura; lanternas vermelhas lisas; setas laranja lisas. Exatamente o que deve ser substituído.

## 5. Arquitetura decidida (implementar)

1. **Superfícies ópticas por sobreposição**: para cada lente acima, uma ferramenta de Editor (como
   `KxPainelOLEDMedir`, que serve de modelo) gera em `Resources/Optica/` uma cópia das ilhas da lente 0,3 mm para fora
   (pela normal), presa ao mesmo renderer, e um JSON com a matriz objeto→lâmpada (mm; x = direita da moto, y = cima,
   z = para fora da lâmpada; origem no centro da lente e na face mais externa). Esconder o vidro original só quando a
   submalha inteira foi consumida (na Ducati o vidro do painel continua).
2. **Shader `KxMotos/Optica`** (opaco, PBR da URP como o `KxPainelOLED.shader`): a superfície é o vidro (F0 ~0,04,
   suavidade alta, reflexos reais) e o interior é renderizado por paralaxe: raio da câmera no espaço da lâmpada
   (posição da câmera em espaço de objeto × matriz), intersecção com planos internos a profundidades em mm e com
   paraboloides (refletores cromados com `GlossyEnvironmentReflection` na normal do paraboloide), LEDs individuais
   (chips de fósforo amarelo quando apagados, branco 5700–6500 K acesos), projetor (lente esférica), lâmpada halógena
   com filamento (3200 K) e capa, guias de luz (DRL) leitosos, matriz de LEDs vermelhos atrás de lente com ótica
   "pillow", setas âmbar (LED ou lâmpada). Ligado: emissão HDR controlada (bloom limiar 1,0), refletor "enche" de luz
   quando o raio refletido passa pelo emissor. Um layout por superfície (palavra-chave por moto/conjunto, gerado como
   em `ArtSources/PainelOLED/gerar_telas.py`); setas podem usar layouts genéricos parametrizados.
3. **Luzes reais por moto** (`KxIluminacaoMoto` + gerente global): spot de farol baixo com cookie gerado (corte
   horizontal com degrau de 15° do lado direito — Brasil), spot de farol alto (mais longo e estreito), ambos filhos da
   peça do farol (seguem guidão, inclinação, suspensão e grau); point lights pequenos âmbar nas setas acesas, vermelho
   na lanterna (forte no freio), branco na placa; cornering na Brutale; temperatura de cor por tecnologia; sombras só
   do farol da moto local nos níveis altos.
4. **Comportamento por moto** (tabela de fichas): ignição → posição/DRL; motor → farol baixo; DRL automático
   (Africa/Ducati); lampejador (tecla K + botão segurado no iPhone); freio dianteiro OU traseiro → luz de freio;
   freio de emergência (BMW pisca; CB500X/Africa ESS com alerta); cancelamento das setas por moto; lâmpada com rampa
   (XJ6F) e LED instantâneo; tudo sincronizado com `KxMotoEletronica` (mesma fase do pisca do painel).
5. **Gerente de luzes** para até 15 jogadores: luzes reais só nas motos próximas/visíveis (moto local sempre),
   orçamento menor no iOS e nos níveis baixos de `Gfx`; além disso só emissão no shader.
6. **Rede**: bits novos no pacote (setas, alerta, alto, freio, emergência, DRL).
7. **Testes** (ferramenta nova no padrão de `Editor/KxTestePainelOLED.cs`): cada moto à noite e de dia, desligada,
   posição/DRL, baixo, alto, lampejo, seta esq/dir/alerta, freio, freio de emergência, curva (cornering), grau,
   1ª/3ª pessoa, neblina, gráficos baixos, várias motos com luz (FPS) + validação Metal/D3D com
   `KxValidarShaderRealista.Batch` (acrescentar o shader novo).

## 6. Armadilhas já descobertas (evite)

- Heredoc/`python` escrevendo C#: `"\n"` dentro de string vira quebra de linha real e quebra a compilação. Use
  `sb.AppendLine(...)` ou corrija com a ferramenta Edit.
- O compilador do Metal recusa função HLSL com vários `return` em `if` ("potentially uninitialized") — o D3D aceita.
  Sempre validar com `KxValidarShaderRealista.Batch`.
- `S("...")` (gerador de strings dos layouts) não pode ficar dentro de ternário.
- Em batch os quadros passam de 0,1 s: ações de teste devem ocorrer no "primeiro quadro da etapa", nunca por
  `t < 0.1f`.
- `SkinnedMeshRenderer` (.glb): assar com `BakeMesh(m, true)` e usar `TRS(pos, rot, lossyScale)` para ir ao mundo.
- Em Unity a face da frente tem o produto vetorial `cross(b-a, c-a)` apontando para a câmera.
- `rm` com variável: use `"${Q:?}/${f:?}"` (o Claude Code bloqueia `rm "$Q/$f"`).
- Ferramentas de teste mudam a hora com `KxCicloDia.HoraFixa` (devolver -1 no fim).

## 7. O que NÃO foi feito ainda

Nenhuma mudança de iluminação foi aplicada ao jogo: só pesquisa, levantamento, ferramentas de levantamento
(`KxIluminacaoLevantar.cs`, `grade_orto.py`, `desenhar_ilhas.py`) e esta documentação. Todo o item 5 está por fazer.
Ao terminar, registrar em `docs/iluminacao/ILUMINACAO.md` e na memória do projeto, e relatar o que não pôde ser testado
(chuva inexistente, iPhone real, multiplayer real com 15 pessoas).
