# KxMotos — revisão de montagem, escapamentos, áudio e rede

Revisão de 06/12/2026. Unity 6000.6.12f1, Windows x64. Os testes físicos de iOS foram adiados expressamente pelo usuário. O fechamento dos artefatos está registrado em `Logs/revisao_oficina/entrega.txt`.

As correções posteriores de câmera alta, corte preso da PCX, transmissão/áudio e travadas estão detalhadas em [CORRECOES_JOGABILIDADE_2026-12-06.md](CORRECOES_JOGABILIDADE_2026-12-06.md), com causas reproduzidas e limites dos testes. Foram executadas 4.974 fases de áudio para todos os 61 perfis e 58 sequências de integração com controles/ponteira reais, sem falha automatizada; não houve escuta humana.

## Catálogo e compatibilidade

Foram analisadas as seis motos: Yamaha XJ6F, Honda CG 125, Honda PCX, Honda CB500X, Honda Twister 300 e BMW S1000 RR.

O catálogo possui 26 alternativas distintas por categoria (25 IDs textuais, identificados junto ao slot) em sete categorias: escapamento, bolha, frente, rabeta, placa/suporte, retrovisores e paralama. A compatibilidade é determinada pelo perfil de cada moto, não pela existência de um prefab genérico. As configurações de mecânica/pneus continuam no sistema de mods; esta revisão não cria modelos substitutos de guidões, manetes, rodas, bancos, garfos ou protetores que não existem nesse catálogo.

São 104 alternativas compatíveis nos seis perfis, mais 70 estados original/sem peça dos 35 grupos existentes: **174 configurações individuais**. A matriz de gameplay contém **3.306 verificações** em 19 cenários por configuração, com zero falhas. A conferência modular registrou 329 verificações sem falha.

Os perfis `Assets/KxMotos/Resources/Pecas/Perfis/moto_0.asset` até `moto_5.asset` guardam as malhas originais separadas, prefab de cada montagem, parent, posição, rotação, escala e articulação. As montagens utilizáveis estão em `Resources/Pecas/Encaixes`. O runtime exige esses perfis; não calcula um encaixe genérico quando faltam configurações. As adaptações geométricas são gravadas na autoria.

As rabetas compactas conservam a junção com o banco e a lanterna. A SA300 do dump foi recusada por não fechar com as estruturas testadas. As conversões naked para XJ6F, CB500X e BMW também foram retiradas da disponibilidade. As quatro frentes alternativas permanecem na CG e na Twister. Configurações antigas de peças que deixaram de ser compatíveis retornam ao original.

## Escapamentos

Onze modelos autorais, editáveis no Blender, com entrada, saída, tubo interno, acabamento, união e três LODs. Os nomes descrevem inspiração de estilo; não são produtos oficiais dos fabricantes nem possuem seus logotipos.

| ID | Estilo | Motos no catálogo |
|---|---|---|
| br_fortuna | Fortuna | CG, PCX, Twister |
| br_torbal | Torbal | XJ6F, CG, CB500X, Twister |
| br_jeskap | Jeskap | XJ6F, CB500X, Twister, BMW |
| br_coyote | Coyote | As seis |
| br_protork | Pro Tork | CG, Twister |
| br_dore | Dore | CG, PCX, Twister |
| br_gemoto | Gemoto | CG, PCX, Twister |
| br_curto | Esportivo curto | As seis |
| br_artesanal | Artesanal em inox | As seis |
| br_direto | Saída direta | As seis |
| br_cano | Somente cano | As seis |

São 49 combinações alternativas de moto/escape. Original e sem ponteira são estados separados. A posição e o eixo dos efeitos vêm da boca da peça instalada. A PCX articula a montagem com o conjunto traseiro; paralamas acompanham direção e suspensão. A pintura dos materiais da alternativa é aplicada a todos os seus LODs.

Fontes autorais: `ArtSources/OficinaBR/*.blend`, `Assets/KxMotos/Art/OficinaRua/*.glb` e `Tools/Oficina/gerar_escapes_rua.py`. Catálogo: `Resources/Pecas/catalogo_rua.json`. Os dados de proveniência do dump ficam em `Assets/KxMotos/Art/OficinaReferencias/origem.json`.

## Áudio

`MotoSomPerfis.cs` define a identidade do motor separadamente do escape. A troca da ponteira não muda número de cilindros ou sequência de combustão.

| Moto | Motor da simulação | Intervalos de combustão no ciclo de 720° |
|---|---|---|
| XJ6F | 4 cilindros, 600 cm³ | 180/180/180/180 |
| CG | 1 cilindro, 124 cm³ | 720 |
| PCX | 1 cilindro, 125 cm³ | 720 |
| CB500X | 2 cilindros, 471 cm³ | 180/540 |
| Twister | 1 cilindro, 291 cm³ | 720 |
| BMW | 4 cilindros, 999 cm³ | 180/180/180/180 |

O DSP combina pulsos, ressonâncias, ruído mecânico/admissão e regimes de giro/carga. O escape modifica grave, médio, agudo, abertura, ressonância e ganho; não consiste em variar o pitch de um único clipe. Há suavização na transição de perfil, partida/combustão, carga e corte. Os eventos do Athlon continuam separados dos pipocos normais. Fontes espaciais distinguem prioridade local/remota e distância; clipes procedurais substituídos são liberados.

Foram renderizadas 61 combinações de motor/escape em PCM: partida, marcha lenta, progressão de giro, plena carga, corte, desaceleração e retomada. O relatório mede cadência, pico, RMS, DC e amostras não finitas. **São síntese autoral e análise de sinal; não gravações de fábrica, escuta humana certificada ou equivalência acústica medida em uma moto real.** WAVs e CSV: `Logs/revisao_oficina/auditoria/audio`.

A sequência da CB500X foi conferida na [documentação primária da Honda](https://hondanews.eu/eu/en/motorcycles/media/pressreleases/34731/cb500x-press-pack). Referências visuais de famílias de produtos: [Jeskap](https://jeskap.com.br/), [Torbal](https://torbal.com.br/) e [Coyote](https://coyoters.com/escapamentos-ponteiras). Não foram incorporados áudios desses sites.

## Persistência e multiplayer

As escolhas são salvas por moto. Prévia não é instalação: cancelar, fechar ou mudar de categoria restaura a escolha confirmada. A oficina mostra instalado/prévia e exige o botão de instalar para confirmar. A câmera de inspeção tem luzes próprias, zoom, foco por componente e oculta o piloto somente durante sua renderização.

`ConfiguracaoMoto.cs` usa um snapshot binário versionado com IDs, cores/acabamentos e remap completo. Limites: 16 KiB, sete slots e até 1.024 entradas de cor. Rejeita truncagens, campos inválidos, NaN, dados excedentes e chaves/slots duplicados. Nenhum caminho de asset é aceito pela rede.

`KxOnlineOficina.cs` envia mudanças por canal confiável fragmentado e ordenado, retém o estado no host e fornece os snapshots aos jogadores que entram depois. O dono é definido pelo transporte. Receber antes do spawn é permitido; troca de moto reaplica a configuração correspondente. Remotos não carregam nem gravam as preferências locais. O pacote rápido v5 inclui combustível e carga de áudio. Todos os participantes precisam usar a mesma versão.

O teste de transporte executou três jogadores em processos Windows separados na mesma máquina: host, cliente e entrada tardia. Conferiu peças, pintura/acabamento, mapas de torque e avanço, mistura, pressão, combustível, identidade sonora, alteração ao vivo, troca de XJ para PCX, saída, descarregamento e reconexão. Foram 79 verificações, com saída 0 dos três processos. Um segundo teste gravou seis motos, encerrou o processo e leu em outro: 6 gravações e 30 verificações de restauração passaram.

Isso valida o transporte local real. **Não foi executada uma sessão entre Windows e iPhone nem uma sessão via internet/Relay.** A aplicação de snapshots em clones remotos por combinação é registrada separadamente na matriz de gameplay.

## Matriz e método dos testes

`Logs/revisao_oficina/auditoria/catalogo.csv` verifica referências, malhas/índices, materiais, prefabs, metadados, LODs e perfis. Resultado estrutural não aprova automaticamente aparência, gameplay ou licença.

`gameplay.csv` registra cada moto, peça, cenário, resultado e observação. `matriz_combinacoes.csv` resume os cenários por combinação. Os cenários usam os controladores reais e PhysX: parada, volume do pneu, aceleração, frenagem, curvas dos dois lados, grau, arrastada, RL, estado de velocidade máxima configurada, suspensão comprimida/estendida, corte, colisão, queda, recuperação/respawn, piloto/garupa, guardar/puxar e snapshot remoto. A velocidade máxima é um estado controlado derivado da configuração, não uma medição de aceleração até Vmax. A amostragem do pneu não é um detector universal de todas as interseções.

As alternativas foram capturadas na moto correspondente; galerias de escapes e folhas de contato ficam em `Logs/revisao_oficina`. A revisão independente de acabamento pontuou seis correções como resolvidas, incluindo rolagem comprovada por eventos UGUI automatizados. As capturas de telefone foram renderizadas no PC. Não foram declaradas pilotagem humana ou execução em iPhone.

Regressões reexecutadas: oficina/combustível 33, grau 62, molejo 10, desgaste 15, efeitos 16 — 136 verificações sem falha. O teste de extensões do pacote foi atualizado para o protocolo v5; o teste antigo truncava offsets da v3 e não representava o novo formato.

Ferramentas: menu **KxMotos → Oficina → Validar catálogo e referências**, `Tools/Oficina/Validar-Oficina.ps1`, helpers em `Tools/Oficina` e regressões em `Tools/Oficina/Regressoes`. O runner usa uma cópia isolada, sem abrir nem fechar o projeto de trabalho do usuário. O teste de rede é uma etapa separada. Os helpers de desenvolvimento não integram o release.

## Problemas encontrados e tratamento

| Problema observado | Tratamento |
|---|---|
| Buffers/índices inválidos ao reaproveitar assets Mesh, causando exceção na CG | Gravação explícita de vértices, atributos, pesos e índices; validação de índices também nas malhas fixas e fragmentos |
| CG com pose/escala incorreta após BakeMesh | Pose por pesos e bindposes para a separação e autoria |
| Faces invertidas na conversão de modelos | Correção de winding quando a transformação inverte a orientação |
| Parte da rabeta PCX classificada como escape | Extração específica dos componentes do conjunto |
| Capa original da Twister e parte da BMW continuavam visíveis | Inclusão da capa e ampliação do envelope do silencioso, preservando o coletor |
| Suportes interferiam no pneu; resíduos de placa/farol | Encaixes por moto, ajuste de geometria na autoria e revisão da extração das superfícies |
| Bases de retrovisores sem ligação convincente | Bases ajustadas aos apoios do guidão, conferidas em vistas frontal/lateral |
| Rabeta SA300 e conversões de frente não fechavam com a estrutura | Recusadas no catálogo; compactas derivadas conservam banco/junções |
| Peças da suspensão com movimento duplicado/incompleto | Articulações tipadas e exclusão do segundo deslocamento visual |
| Pintura perdida ao mudar LOD ou restaurar | Grupo de destinos por material e restauração de todos os aliases |
| Ausência de sincronização das peças/cores/mapas detalhados | Snapshot confiável, cache do host, restauração após spawn e troca |
| NaN podia escapar do decoder como exceção | Captura de InvalidDataException e teste de rejeição |
| Clipes procedurais substituídos permaneciam alocados | Propriedade e liberação explícita dos clipes |
| Prévia/rolagem/inspeção visual insuficientes | Instalação separada, cancelamento, posição da lista preservada, luz e foco |

## Desempenho, arquivos e limites da entrega

As ponteiras têm três LODs e adaptadores acompanhando seus níveis. Materiais são compartilhados; cores usam MaterialPropertyBlock. Fontes de áudio têm prioridade espacial. A sincronização consulta revisões antes de serializar, envia somente mudanças e não reinstancia peças por quadro. Arquivos de autoria sem dependência foram retirados de Resources; `auditoria/recursos.txt` registra a contagem e bytes, sem confundir isso com tamanho comprimido do build.

Não foram medidos FPS mínimo, pico de memória ou consumo de bateria em aparelhos iOS. A compilação C# para o alvo iOS e sua limitação estão em `auditoria/ios_compilacao.txt`; ela não é build Xcode/IL2CPP nem teste de Metal. O usuário fará a etapa física posteriormente.

Arquivos centrais novos: MotoMontagem, MotoOficinaPerfil, MotoPecasSlots, MotoPecaModelo, MaterialOrigemPeca, PecaArticulada, OficinaCatalogo, MotoSomPerfis, ConfiguracaoMoto, KxOnlineOficina, HudMontagem, MotoPersonalizacao e OficinaPreview. Integrações: EngineAudio, ExhaustFx, RabetaDesgastavel, MotoCursoVisual, MotoController/Net, KxGame e KxOnline. Autoria/QA: KxImportarRua, KxImportarPecas, KxOrganizarPecas, KxValidarOficina, Tools/Oficina, modelos e perfis. DESIGN.md e seu sidecar documentam o sistema visual preservado. O inventário exato de scripts/recursos e hashes está em `Logs/revisao_oficina/arquivos_e_hashes.csv`; alterações anteriores do usuário, como QualitySettings e importador de mapa, não foram revertidas.

**Licenças:** CREDITOS.txt registra XJ6F e BMW com restrição não comercial. O dump do Projeto Grau 2 documenta origem, mas não comprova licença comercial das peças extraídas. As novas ponteiras são autorais, porém isso não libera os modelos base nem os outros assets. Esta revisão técnica não constitui liberação jurídica/comercial.

O relatório aprova somente as verificações efetivamente executadas. Não declara ausência universal de bugs, equivalência perfeita com motos reais, combinações simultâneas de todo o catálogo em produto cartesiano ou testes de plataformas que não foram executados.
