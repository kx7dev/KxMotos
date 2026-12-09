# Auditoria das motocicletas — controle de execução

Solicitação: retomar as alterações interrompidas, corrigir modelos e mecânica, validar as seis motos sem apagar trabalho anterior. O histórico fornecido é contexto; os resultados precisam de nova evidência nesta execução.

## Critérios e estratégia

Preservar o projeto Unity 6000.6.12f1, os GUIDs, materiais, catálogo e dados de jogadores. Investigar usando a montagem real do jogo, exportar a geometria avaliada para Blender 5.3 e corrigir o asset quando o defeito for de modelagem. Separar esterço, curso do garfo, rotação dos eixos e articulação da balança. Testar em cópia isolada; o editor de trabalho permanece aberto. Nenhum limite escolhido por conveniência será apresentado como medida do fabricante.

## Estado por motocicleta

| Moto | Modelo Blender | Direção | Garfo/paralama | Balança/freios | Física/manobras | Peças/persistência | Rede | PC/iOS |
|---|---|---|---|---|---|---|---|---|
| XJ6F | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |
| CG 125 | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |
| PCX | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |
| CB500X | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |
| Twister 300 | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |
| BMW S1000RR | pendente | pendente | pendente | pendente | pendente | pendente | pendente | pendente |

## Pendências rastreáveis

- [x] Recuperar arquivos da direção, paralama, balança e testes existentes.
- [x] Identificar catálogo e ferramentas instaladas (Unity 6000.6.12f1, Blender 5.3).
- [x] Preservar snapshot de entrada e hashes (`ArtSources/KxBlender/backup/entrada_codex`; scripts, editor, seis GLBs, peças e patch anterior).
- [ ] Reproduzir geometria atual no Unity; verificar exportador e varredura antes de confiar nos resultados.
- [ ] Conferir cada modelo no Blender, malhas, materiais, pivôs, partes fixas/móveis e corrigir defeitos confirmados.
- [ ] Corrigir dianteiras, cabos, batentes e paralamas; varrer direção combinada com suspensão.
- [ ] Validar balanças, discos, pinças e folga de pneus durante frenagens e curso.
- [ ] Revisar física individual e conflitos entre atualizações visuais.
- [ ] Rodar regressões, personalizações, salvar/carregar/trocar e multiplayer disponível.
- [ ] Compilar e executar player PC; medir desempenho disponível.
- [ ] Validar alvo iOS disponível e registrar limites de Xcode/aparelho.
- [ ] Consolidar relatório, arquivos alterados e evidências visuais reais.

## Evidências iniciais

A árvore já contém alterações extensas sem commit. MotoDirecao e MotoParalamaDivisao existem e estão conectados em KxGame/MotoOficinaPerfil. Há backup do GLB original da CG. Isso confirma arquivos e integração textual, não aprovação geométrica nem execução dos testes.

## Retomada técnica (estado de trabalho)

- QA principal: `C:/Users/kx/AppData/Local/Temp/KxMotos-Direcao-QA`. QA de regressão: `C:/Users/kx/AppData/Local/Temp/KxMotos-Grau-20261206`. Nunca abrir duas instâncias na mesma QA. Editor do projeto original permanece aberto.
- Os seis GLBs foram efetivamente importados no Blender 5.3: 118 BMW, 121 CB500X, 48 CG, 118 PCX, 263 Twister e 69 XJ6F = 737 componentes. Cenas, relatórios por componente e três vistas em `ArtSources/KxBlender/InspecaoCodex/<moto>`.
- `KxAuditarMecanica` confirmou numericamente contra `bones * bindposes` que, nesta Unity 6000.6, `BakeMesh(true)` é o caminho correto para aplicar depois `localToWorldMatrix`. `false` gerou erro de até ~0,73 m na CG. O exportador anterior estava correto nesse ponto. Os primeiros snapshots do novo harness com `false` foram substituídos e não devem ser usados.
- Ainda há contatos indicados pelo script de varredura antigo. A visibilidade dele usa centróides dos triângulos, não pontos reais de interseção. Não confundir esses indicadores com defeitos confirmados nem desfazer as correções anteriores da BMW.
- XJ6F: reprodução real em `Logs/motos_codex/xj_sem_frente`. Falha confirmada na divisão por centróides/altura e em dependências de bolha/espelhos. Autoria em `ArtSources/KxBlender/FrenteXJ`: partição de ilhas completas, corte contínuo da bolha via bmesh com interpolação de UV/normais, inclusão da moldura/fixadores, painel e piscas. Ferramenta `KxAutoriaFrenteXJ.Exportar/Importar`. A última importação (16 componentes) está na QA principal; copiar novamente assets `FrenteRevisada` e perfil 0 para o projeto após validação. A cópia anterior de 15 componentes já foi sincronizada, mas ainda deixava a moldura.
- `MotoMontagem`: dependências visuais não apagam as escolhas salvas; bolhas sem frente são suprimidas, espelhos originais de XJ/BMW dependem da carenagem. Prévia/cancelamento e espelhos alternativos no guidão devem ser retestados. Perfis 0/5 possuem os flags. `KxPrepararPerfis` preserva as partições marcadas `revisadoBlender` e novos campos.
- `MotoDirecao`: cópia flexível agora recebe MaterialPropertyBlock e todos os submateriais, com listas reutilizadas. O teste real de pintura e idempotência passou nas duas motos com cabos flexíveis no ensaio inicial.
- `KxTesteAcessoriosMecanicos -semPares`: 84 verificações, uma falha: CG sem balança (confirmado que faltam os nós KX_Balanca). Resultado em `QA principal/Logs/mecanica/acessorios.csv`.
- `KxTesteGameplayOficina` reexecutado: primeira execução atual deu 34 falhas só em escapes PCX. O cálculo esperado do teste tinha sinal negativo, enquanto uma rotação positiva em X deve subir a extremidade atrás do pivô. Corrigido o sinal da expectativa, sem alterar a física para satisfazer teste errado; nova execução `QA regressão/codex_gameplay2.log`.
- Em andamento: `KxAutoriaBalancaCG.Exportar` na QA principal (`codex_cg_fontes.log`). Produz `Builds/AutoriaBalancaCG/entrada.json` com Rest_* estáticos (a CG tem frente com skinning e corpo traseiro estático). Novo campo `Original.balanca` e `pivoBalancaAutorado` permitem instalar malhas separadas no Blender sem mudar GLB, nomes, esqueleto, GUIDs ou dados. Ainda precisa criar/rodar o script Blender, importar e validar. Os suportes de freio traseiro `RearBrakeHolder*` deverão acompanhar a balança.
- O harness de snapshots foi corrigido para encontrar `MotoCursoVisual` em filhos (`DesgasteRua`), não só na raiz. Reexportar os estados depois dessa correção antes de validar suspensão.
- A exceção `ArgumentOutOfRangeException` em `UnityEditor.Search.SearchDatabase` aparece ao iniciar as QAs; é do índice do editor. Não contá-la silenciosamente como console limpo, nem atribuí-la aos controladores do jogo.

### Atualização após autoria e primeiros testes completos

- CG: a partição Blender foi concluída em `ArtSources/KxBlender/BalancaCG`. Quatro malhas e 178 ilhas do braço/corrente/case separados. O pivô inicial por extremidade foi descartado: o script agora encontra unicamente a ilha cilíndrica transversal do eixo, seção circular de ~14 mm na escala do modelo; centro `(0, 0.0855112225, 1.1410074234)` em raios a partir do cubo. Fonte geométrica e limites da ilha em `final/auditoria.json`. Não confundir isso com medição CAD do fabricante.
- Assets CG e perfil 1, e a revisão XJ de 16 componentes, já foram copiados da QA para o projeto. Os GLBs não foram reexportados: esqueleto/nomes/referências preservados. A autoria existe nos meshes .asset e nos .blend.
- `QA regressão/codex_gameplay2.log`: **174 alternativas individuais × 19 = 3.306 verificações, zero falhas**.
- `QA regressão/codex_acessorios_otimizado.log`: **4.089 pares de alternativas montados nas duas ordens compatíveis; 4.176 verificações, zero falhas**, incluindo balança CG e pintura dos cabos. Isso não equivale ao produto cartesiano de todas as categorias nem a prova de não interseção.
- Custo confirmado: `MotoMontagem` recalculava toda a rabeta mesmo ao trocar peças dianteiras. Agora só Escape/Rabeta/Placa invalidam desgaste; `RabetaDesgastavel` rejeita caixas estáticas fora da região traseira antes de copiar dados da malha. Validar novamente desgaste/cancelamento/retomada depois dessas mudanças. O ensaio anterior de pares na QA principal foi interrompido para usar o ensaio otimizado e não foi contado como aprovado.
- `KxCompilarIOSOficina` passou inicialmente na QA de regressão; repetir no estado final. Corrigida a mensagem herdada que dizia que o usuário tinha adiado o teste físico: nesta solicitação ele pediu validação completa. Windows não valida Xcode/Metal/iPhone e isso deve permanecer explícito.
- `KxAuditarMecanica` agora exporta metadados de centro/eixo das rodas e classifica renderers com skinning pelos pesos realmente usados (não só pelo pai do renderer). Também congela a suavização de heave via caminho remoto durante snapshots e restaura `remote=false` antes de testar oficina. Os snapshots anteriores à correção de congelamento não chegaram ao curso máximo solicitado; não apresentá-los como teste de curso integral.
- Primeira varredura pneu/peças (nove poses, antes do congelamento completo) em `Logs/motos_codex/pneus`: XJ/CB500X/BMW zero encontros; CG 21, PCX 26, Twister 18 encontros. São indicadores geométricos em análise. PCX: Object_83 (garfo) e Object_53 (pequena peça plástica) tocam o pneu dianteiro já no neutro; Twister: Object_534 (hugger) e Object_554 (corrente) tocam o pneu traseiro. Render dos pontos em `Logs/motos_codex/pcx_pneu` e `twister_pneu`. CG toca carroceria/pneu na compressão e a frente precisa conferência de componentes.
- Em andamento: `KxAutoriaComponentes.Importar` na QA de regressão, log `codex_componentes_import.log`. Usa superfícies recompostas do fixed + fragmentos de Frente/Bolha, resolve ilhas por área no Blender, sem mudar forma/UVs/bones. Revisão de 1 renderer CG, 5 PCX, 3 CB500X, 17 Twister, 11 BMW. **Ainda copiar os assets e perfis 1..5 da QA para o projeto depois de inspecionar a integração.** Fontes nativas estão somente na QA em `Assets/KxMotos/Editor/FontesComponentes`; preservar cópia fora de Assets para reprodução. Autoria Blender e entrada/saída em `ArtSources/KxBlender/Componentes/<tipo>/analise`.
- Scripts novos de trabalho: `kx_malhas_io.py` (leitor binário), `kx_validar_pneus.py` (BVH pneu/peças), `kx_componentes.py` (partição por ilhas), além dos autores/testadores em Tools/Oficina.

## Limites de conclusão

Não equiparar testes estruturais a ausência universal de interseções; não equiparar alternativas individuais a todas as combinações; não equiparar compilação C# iOS a execução em iPhone. Pendências só serão concluídas com caminho para evidência e escopo do teste.

### Estado mais recente — garfos e novas indicações do usuário

- O usuário acrescentou: pequeno fragmento projetado perto da cabeça na XJ sem frente, possivelmente relacionado à rabeta/placa; e bengalas saindo das mesas em movimento em TODAS as motos. Ambas as verificações permanecem obrigatórias, sem declarar resolução por suposição.
- XJ: snapshots novos e Blender em `Logs/motos_codex/xj_sem_frente_final`, `xj_piloto_sem_frente`, `xj_fragmento_cabeca`. Nenhum fragmento foi confirmado perto da cabeça nessas poses novas; isso NÃO prova que o relato esteja resolvido. As escolhas lidas da cópia do registro mostram frente/bolha/retrovisores/escape ausentes e rabeta/placa originais. O desgaste salvo `kx_rabeta_gasta_0` é **1.0** (Int64 com bits de double), detalhe que faltava na primeira reprodução. Não alterar esse save.
- `KxExportarAcessorios` exporta as sete opções Rabeta/Placa da XJ sem frente. Sem desgaste: QA regressão `Logs/mecanica/estados/0/acessorio_*`; com desgaste máximo: `E:/KxMotos-QA-20261206/xj_rabeta_gasta/0`. Espera o cálculo assíncrono de desgaste antes de capturar. Continuar a localizar o fragmento e verificar tampas/interiores após desgaste.
- Garfos: a heurística em MotoCursoVisual movia partes FIXAS do motor/quadro (Twister Object_300/302/304/306/313 e PCX Object_67) só por estarem perto da roda. Agora exige origem na direção; rodas com skinning também são excluídas pelos ossos, evitando uma segunda transformação. Ainda precisa conferir geometricamente todos os encaixes e reexecutar regressões com esse ajuste.
- CG: autoria em `ArtSources/KxBlender/GarfoCG` reconstrói quatro renderers, separa slider, mesa/comandos, paralama e sanfonas. A ligação do fole foi medida **ao longo do eixo inclinado**, não pela altura da caixa: havia ~34,5 mm até o assento do slider. A extensão no Blender leva a boca até o assento com 2 mm de sobreposição. `MotoGarfoFlexivel` usa dois ossos no GPU; `Original.poseDirecao/cursoFrente/flexivelFrente` e `Fragmento.poseDirecao` preservam essa autoria. Validar visualmente o estado mais recente, não os previews antigos com extensão de só 13,5 mm. As primeiras montagens geraram MissingReference ao trocar MeshRenderer por SkinnedMeshRenderer; cachear materiais ANTES da troca corrigiu a causa.
- Limites de suspensão: heave e arfagem agora compartilham o orçamento de curso dos dois eixos, descontando sag da pose carregada; reduzir arfagem se os dois intervalos não têm interseção. Não prender a roda elevada durante grau/RL. Sem closures/alocações adicionadas no Update. Cursos de referência em metros XJ .13/.13, CG .115/.082, PCX .10/.10, CB500X .15/.135, Twister .13/.12, BMW .12/.117. Frequências CG 2.7/3.2 e PCX 2.6/2.8 são calibrações do jogo, não constantes de mola medidas. O ano exato dos assets não está identificado; documentar referências e essa limitação.
- Regressão após limites (antes das últimas autorias de garfo): **3.306 gameplay sem falhas**, Grau **62/0**, Rua **15/0**, Molejo **10/0** na QA de regressão (`codex_gameplay_curso.log`, `codex_curso_*.log`). Ainda repetir as verificações afetadas no estado final.
- Folgas Blender em `ArtSources/KxBlender/Folgas`: PCX pneus 100/120 mm (referência de geração moderna, ano não confirmado), presilha Object_53 reperfilada; Twister pneu traseiro 150 mm e arco do hugger Object_534. A primeira tentativa de arco movia suportes indevidamente; foi descartada, máscara final limita a superfície externa, deslocamento máximo ~36,4 mm. Verificar novamente após importação segura.
- Varredura de nove poses com limites novos (`Logs/motos_codex/pneus_curso`) deu XJ/CB500X/Twister/BMW zero contatos; CG/PCX ainda têm contatos, portanto não aprovadas. Após autoria do garfo CG eliminou o encontro dianteiro; persistem os traseiros (carroceria, paralama, placa e banco) na compressão de 54 mm. PCX precisa montar corretamente a unidade motor/CVT/airbox oscilante e rever a folga do garfo Object_83; contatos de carenagem em batente também pendentes.
- **Falha de ferramenta de autoria identificada e em correção:** `EditorUtility.CopySerialized` sozinho, ao reimportar Mesh com outra contagem de vértices, deixou buffers nativos antigos (BMW Object_64, índice 158 para 158 vértices). Não mascarar esse erro no desgaste. Novo `KxMeshAutoria.Guardar` atualiza explicitamente os buffers, preserva GUID/atributos e valida todos os índices. `KxAutoriaComponentes.ReimportarSeguro` regravou cinco perfis SEM precisar montar uma moto inválida. Assets ComponentesRevisados e perfis 2..5 foram sincronizados da QA para o projeto; perfil CG preserva a autoria de garfo. Rodando `KxMeshAutoria.Batch` na QA regressão e reimportando garfo CG com o mesmo gravador na QA principal. Verificar também assets obsoletos que tenham ficado em Resources.
- Novas capturas de garfo usam 27 poses por moto (heave neutro/comprimido/estendido × arfagem neutra/freada/aceleração × esterço centro/ambos batentes), com metadados reais. Primeiro ensaio em `E:/KxMotos-QA-20261206/garfos` parou ANTES da BMW por causa do buffer inválido acima; não contar como seis motos aprovadas. `movimentos.txt` identifica quais nós o controlador move. Reexecutar depois da correção dos buffers e da seleção de peças.
- Disco C chegou a 218 MB e interrompeu uma exportação; esse ensaio não foi contado como aprovado. Builds ANTERIORES da QA regressão (6,42 GB, não os fontes ou saves) foram movidos de forma reversível para `E:/KxMotos-QA-20261206/builds_anteriores`. C voltou a ~9,7 GB. Novas capturas grandes vão para E, que tem espaço disponível.

### Ampliação solicitada: três novas motos e áudio de todo o catálogo

Adicionar os GLBs fornecidos de MV Agusta Brutale 1000 Serie Oro 2019, Honda CRF1100L Africa Twin 2023 e Ducati Streetfighter V4 S 2021, preservando os seis índices existentes (novas entradas 6/7/8). Não basta aparecer no catálogo: medir modelo no Blender, integrar rodas, direção, garfo, balança/freios, piloto/garupa, oficina/escapes, física, persistência, rede e testes das nove.

Recriar/revisar áudio dos nove motores e variações de escape, com referências reais pesquisadas. Testar reduzidas, subida de marcha, limitador, aceleração com embreagem e com freio, retomadas, baixa/alta rotação, troca de moto e sincronização. Evitar timbre fino/apito, estalos artificiais, filas de pipocos, clipping e perda de identidade entre motores. Não chamar síntese de gravação original do fabricante.

- [ ] Importar e auditar os três GLBs fornecidos no Blender, preservar hashes/originais.
- [ ] Medir e integrar as três fichas individuais no jogo e na oficina.
- [ ] Pesquisar referências de arquitetura/combustão/timbre e registrar fontes.
- [ ] Refazer síntese e transições de áudio, com variações por escape.
- [ ] Estender testes para o catálogo completo de nove e rodar builds/execução/rede/persistência.

Pesquisa inicial: ficha oficial Honda 23YM confirma Africa Twin 1084 cc, virabrequim 270°, 75 kW e 105 Nm; brochure Ducati MY21 confirma V4 90°, Twin Pulse, 1103 cc, 208 hp e 123 Nm; comunicado MV 05/11/2018 descreve a Brutale 1000 Serie Oro com 998 cc, quatro cilindros e 208 hp. Continuar buscando referências de som, sem copiar gravações sem autorização.

### Validação intermediária concluída, anterior à reconstrução integral dos garfos

As **21 rotinas** em `QA regressão/Logs/codex_suite_resultados.json` terminaram com ExitCode 0: integridade (528 meshes), oficina, pés, ré, garupa, codec, áudio, terreno/câmeras, estabilidade, áudio/marchas/escapes, integração, conferência modular, gameplay (3306), posto, grau, molejo, rua, efeitos e scripts iOS. Isso é evidência desse estado intermediário; novas autorias e novas motos exigem reexecuções adequadas.

`KxAutoriaGarfos` agora exporta fontes completas ANTES dos recortes e do curso, recuperando o paralama inteiro (os recortes antigos deixavam pedaços imóveis). Fontes nativas na QA principal `Assets/KxMotos/Editor/FontesGarfos`; entradas e cenas em `ArtSources/KxBlender/Garfos/<0,2,3,4,5>`. A CG já tem autoria específica. `kx_garfos.py` particiona com dados/regras individuais: XJ separa cuff do paralama e hose flexível; CB500X inclui seu paralama original inteiro; Twister separa caliper/guia/hoses do arco do paralama. `regras.json` registra as decisões. Campo `Original.cursoAutorado` protege partes fixas da heurística de movimento. **Importação de todos os cinco conjuntos está em andamento na QA principal**, log `codex_garfos_importacao_completa.log`; ainda validar antes de copiar os novos assets para o projeto.

### Garfos — projeção axial e autoria integral publicadas

- `KxTesteFixacaoGarfo`: **810 poses, zero falhas**, QA principal `codex_fixacao_garfo2.log` e `Logs/mecanica/fixacao_garfo.csv`: seis motos × grau/RL (-30, 0, 70, 120, 148°) × inclinações (-25,0,25°) × três cursos × três esterços. Amostra vértices da estrutura superior no referencial da direção e exige deslocamento inferior axial. Não certifica ausência de interseções.
- Causa geral corrigida em `AtualizarEixosSuspensao`: o caminho de grau/RL passava a deslocar o eixo verticalmente no mundo; agora o deslocamento permanece no eixo da bengala, limitado ao curso disponível. Partes superiores não recebem o curso do slider.
- Cinco conjuntos integrais de `GarfosRevisados` e perfis 0/2/3/4/5 sincronizados da QA principal para o projeto; fontes nativas arquivadas em `ArtSources/KxBlender/Garfos/FontesNativas`. A CG mantém autoria específica.
- Varredura de superfície: XJ, CB500X, Twister e BMW **27 poses cada, zero contatos com pneus**. CG e PCX continuam com encontros que exigem correção; não aprovadas nesse critério.
- Corrigido descompasso de GUIDs das cópias de QA: perfis PCX/Twister apontavam para Folgas de outra QA, deixando pneus invisíveis. O projeto fonte já continha os assets corretos; sincronizada a pasta inteira para QA e repetida a exportação. Testes agora exigem geometria visível dos dois pneus. Não contabilizar a primeira varredura sem pneus.

### Novas motos — montagem real comparada com Blender

- As três importações foram abertas no Blender: 122 MV +114 Africa Twin +69 Ducati =305 componentes adicionais; zero vértices não finitos/zero faces sem área no inventário inicial. Originais em Downloads preservados, hashes em `ArtSources/KxBlender/Novas/*/glb.json`.
- `kx_novas_medidas.py`, `kx_novas_apoios.py` e `kx_novas_fichas.py` medem geometria, direção, roda, balança, manoplas, eixo da borracha e três seções físicas de cada manete. `MotoNovas.cs` gerado dessas medidas, ainda sem adicionar as entradas ao catálogo do projeto original até finalizar perfis.
- Montagem real na QA principal: **6 MV:109 fontes, 7 Africa:98, 8 Ducati:59** (rodas excluídas da autoria da oficina). Eixos Unity conferem com Blender em aproximadamente 0,02 mm, log `codex_novas_export.log`. Mantidos índices antigos 0..5.
- MotoModelos agora encontra pneus com skinning mantidos na raiz pelos pesos de ossos; necessário à MV. `MotoRodas` faz a mesma associação para excluir rodas do desgaste de rabeta e exigir pneus visíveis nos testes.
- O codec de configuração aceita o tamanho real do catálogo, preservando bytes/versão/índices antigos. Capacidades individuais estendidas; fichas físicas individuais adicionadas. Pontos intermediários de torque, inércia, corte, centros de massa são calibrações, não telemetria. Relações MV ainda são calibração, não tabela de dentes confirmada.
- Primeira síntese revisada elimina os três tons senoidais sobrepostos, usa ressonâncias largas e pulsos de pressão. Publicação imutável da configuração evita misturar cadência e amplitudes ao trocar motor; estalos antigos são descartados por geração; suavização RPM/gás/carga/DC usa segundos. Primeira bateria:61 perfis/escapes, zero falhas de sinal/cadência (QA regressão `codex_audio_pressao.log`). Ainda estender às nove, 44.1/48 kHz e transições reais; não certifica equivalência acústica a gravação real.
- O cache Library da QA de regressão foi movido para `E:/KxMotos-QA-20261206/Library-Regressao`, com junction no caminho antigo, preservando fontes/saves e liberando C. O editor original continua aberto.
- Sanfonas CG: diâmetro inferior remodelado no Blender pelo assento medido do próprio slider, preservando o bocal superior. Nova varredura27poses: nenhum contato dianteiro, mas84 encontros traseiros em7peças ainda em análise. Ainda sincronizar GarfoCG da QA depois da validação final.

### Última atualização — áudio e integração das nove

- Correção do seletor: `shiftIgnicaoTimer` separado de `shiftTimer`. Reduzidas e mudanças com embreagem puxada preservam ignição; tentativa de subir além da última marcha não reinicia troca. O bit de corte na rede agora espelha o corte real. `KxTesteAudioTransmissoes`:120 verificações, zero falhas em44.1/48kHz, incluindo zero alocações no callback, descarte de estalos da moto anterior, estéreo e silêncio ao guardar.
- `KxDiagnosticoMarchasAudio`:5598 fases de transmissão, zero falhas; `KxDiagnosticoAudio`:18 cenários, zero falhas, cobrindo nove perfis de motor (banco de controlador, não nove modelos 3D rodando).
- A primeira matriz de44.1/48kHz falhou em DC de alguns monocilíndricos após saturação. Causa corrigida: filtro adicional DEPOIS da não linearidade. Reexecução `QA regressão/Logs/audio9_dc_resultados.json`: **67 perfis moto/escape em cada taxa, zero falhas**, mais transmissões120/0. Ainda repetir matriz quando os escapes compatíveis das novas forem publicados.
- `SomPonteira` agora gera timbre individual do estalo conforme cilindro/escape; `ExhaustFx.ConfigurarSom` reconstrói clips nas mudanças. Múltiplas bocas nativas suportadas: quatro MV, duas Africa/Ducati, preservando a CB500X dupla. Reancoragem da boca no renderer/osso visível original e BakeMesh(true). Essas mudanças de FX ainda precisam das regressões de integração/native.
- Novas peças particionadas no Blender:109 fontes MV,98 Africa,59 Ducati. Regras/ajustes e .blend em `Novas/*/particoes`; espelhos MV de ponta de guidão identificados individualmente; quatro ponteiras removíveis separadas, rack/malas Africa protegidos contra remoção junto da rabeta.
- Coletores autorados em Blender `ArtSources/OficinaBR/Adaptadores/coletor_6/7/8.blend`. A primeira preparação de encaixes parou por coletor ausente e não foi aprovada. Após importação, `codex_novas_encaixes2.log` gerou10/15/9 encaixes nos perfis6/7/8. **Ainda não publicar o catálogo no fonte: faltam suportes físicos de garupa, calibração/validação dos pés, interiores de escape e validação geométrica dos acessórios.** Motos novas continuam só no catálogo da QA principal.
- PCX: o exportador integral de garfos foi rodado quando a antiga referência de Folgas estava nula na QA. Por isso reintroduziu a presilha53 original. Remodelagem reaplicada diretamente no conjunto integral, mais a saliência interna do garfo83. Assets GarfosRevisados/moto_2 e perfil2 atualizados no fonte; exportando27poses novas antes de certificar folgas.
- GarfoCG de diâmetro corrigido e perfil1 também sincronizados para o fonte. Traseira CG ainda não aprovada. Captura de contatos em `Logs/motos_codex/cg_contatos_rear`: arco de paralama/parte inferior do banco/placa tocam em compressão; os amortecedores traseiros não acompanham o braço (confirmado visualmente). Não mascarar limitando artificialmente o curso.
- Exportador `KxAutoriaTraseiras` capturou5 fontes CG e9 PCX, união de parte fixa e fragmentos preservando categorias. Dados/meshes nativos em `ArtSources/KxBlender/Traseiras`. A primeira tentativa falhou porque o material Borracha não estava no filtro do exportador; corrigido, segunda execução ExitCode0. Ainda autorar/reintegrar correções traseiras.
- XJ: duas novas vistas com desgaste máximo e câmera30° (`xj_cabeca_30`, `xj_cabeca_30_lateral`) não reproduzem o fragmento relatado. **Não declarar o relato resolvido.** Continua a necessidade de localizar resíduo de rabeta/placa ou provar sua origem.

### 07/12/2026 — Novas motos publicadas no projeto (continuação após o Codex)

- Estado encontrado: fichas (`MotoNovas.cs`), física, direção e som das nove já estavam no fonte; perfis/peças das novas só existiam na QA principal (`Temp/KxMotos-Direcao-QA`). Último passo do Codex (instalar apoios 6/7/8) terminou sem erro.
- GLB da CG no fonte e nas duas QAs = original (sha256 E0507C30…). A reexportação do Blender ficou em `ArtSources/KxBlender/backup/Honda CG 125.reexport_blender.glb`. Não reexportar GLBs de motos.
- QA principal sincronizada com o fonte (MotoCG, MotoSomPerfis e ferramentas de áudio/gameplay) mais o registro das novas em `MotoModelos.Fichas`. `KxTesteAcessoriosMecanicos` passou a percorrer todo o catálogo (antes `tipo<6`).
- Regressões na QA principal com as nove motos, todas ExitCode 0:
  - `KxTesteGameplayOficina`: 235 combinações, 4465 verificações, 0 falhas (6: 323, 7: 475, 8: 323 verificações).
  - `KxTesteFixacaoGarfo`: 1215 poses (9 motos), 0 falhas.
  - `KxTesteAcessoriosMecanicos`: 5160 pares acumulados, 0 falhas (6: 226, 7: 527, 8: 226 pares).
  - `KxTestePesCompleto`: 2412 apoios, 0 falhas de IK/joelho (72 por moto nova).
  - Áudio com os escapes publicados das novas: `KxTesteAudioRua` 76 perfis moto/escape em 48 kHz e 76 em 44,1 kHz, 0 falhas (6: 5, 7: 6, 8: 4 perfis); `KxTesteAudioTransmissoes` 120 verificações, 0 falhas. Análise de sinal, não escuta humana.
- Publicado no fonte (sem sobrescrever nada existente, GUIDs da QA preservados, nenhum conflito de GUID): 900 arquivos novos em `Resources/Pecas` (Perfis moto_6/7/8, Novas/6-8, Preparadas, Encaixes, Adaptadores coletor_6-8, Apoios 6-8) e `catalogo_rua.json` com as compatibilidades das novas. Backup do estado anterior em `ArtSources/KxBlender/backup/antes_novas_*`.
- `MotoModelos.Fichas` agora inclui Brutale (6), Africa Twin (7) e Streetfighter V4 S (8): as três aparecem na escolha de moto. Créditos (VTX, CC BY-NC-SA 4.0) adicionados em `CREDITOS.txt` e na tela de créditos; espaçamento da lista ajustado para caber.
- O editor aberto no fonte recompilou e importou os assets novos sem `error CS`; os mesmos scripts compilam na QA em batchmode.

Pendências reais:
- Africa Twin: 2 faces de `Object_40` (plástico acima do pneu traseiro) tocam o pneu só na pose de compressão máxima com aceleração (`Logs/motos_codex/contatos_africa.json`).
- CG: amortecedores traseiros não acompanham a balança; contatos traseiros em compressão (arco do paralama, banco, placa). Não aprovada; não mascarar limitando o curso.
- PCX: contatos no garfo/traseira ainda não recertificados.
- Relações de marcha da MV e pontos intermediários de torque continuam sendo calibração, não dado de fábrica.
- Não houve pilotagem manual nem teste em dispositivo: validar no editor.

### 07/12/2026 (2) — Africa Twin corrigida; CG e PCX retiradas da escolha

- Africa Twin: `Object_40` (plástico acima do pneu traseiro) afastado do pneu com folga de 8 mm por `Tools/Oficina/KxAutoriaFolgaPneus.cs` (perfil real do pneu nas poses de curso, arfagem e esterço; só triângulos perto do pneu são subdivididos; deslocamento máximo 9,4 mm). Malha em `Resources/Pecas/Folgas/moto_7`, perfil `moto_7` atualizado. Validação `kx_validar_pneus.py`: 27 poses, 0 contatos (antes 3). `KxTesteAcessoriosMecanicos`: 0 falhas (moto 7: 527 pares). Backup do perfil anterior em `ArtSources/KxBlender/backup/antes_folga_africa_*`.
- CG 125 e PCX: correções interrompidas a pedido do usuário. Nada delas foi copiado da QA. As duas foram retiradas do jogo de forma reversível: `KxGame.MotosDesativadas = { 1, 2 }` esconde as duas da troca de moto (pausa) e da garagem; uma CG/PCX salva como moto atual vira a próxima disponível. GLBs, perfis, assets e números de tipo continuam (saves e multiplayer). Para reativar: tirar o número da lista.
- Trabalho parcial da CG/PCX guardado só na QA `E:/KxMotos-QA-20261206/KxMotos-Direcao-QA` (amortecedores articulados da CG em `Resources/Pecas/Amortecedores/moto_1`, `AmortecedorArticulado.cs`; fontes também em `Tools/Oficina/Runtime`). Na última validação ainda restavam contatos no para-lama interno da CG (12 poses) e na traseira da PCX (3 poses).
- As QAs em `%TEMP%` foram apagadas pela limpeza do Temp (02:49) e recuperadas da Lixeira; a principal foi movida para o E:.
