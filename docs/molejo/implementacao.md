# MOLEJO do KxMotos

## Estado encontrado

O projeto usava `MolejoPG2` com uma única mola vetorial a 2,2 Hz. O deslocamento do quadril passava por uma saturação de 60 mm, um multiplicador de 0,35 e uma redução para 25% durante o grau. A câmera em primeira pessoa seguia a posição do peito com um filtro de 80 ms. O ajuste geométrico da postura ainda podia consumir a reserva de flexão do cotovelo no grau. O garupa usava uma instância separada do mesmo modelo simplificado.

O Claude havia criado a bancada e capturado as sete motos em `%TEMP%/KxMotos-Escape-QA`. Também havia uma primeira configuração sem ligação com a pose, na mesma cópia temporária. A implementação no projeto real foi retomada a partir dos arquivos existentes em disco. O backup contém os scripts de entrada, o hash Git e o patch das alterações rastreadas no início da tarefa. [Backup](../../Backups/Molejo_Entrada_Codex/)

## Referência do Projeto Grau 2

A investigação de leitura identificou a mola vetorial do `BikerAnimationController`, o contrapeso de grau, o `AplicadorDoMolejo`, o catálogo e os presets internos. A cadeia autorada inclui IK e apoios de mãos e pernas. A evidência recuperada atribui parte do movimento no grau ao contrapeso e às poses de manobra. O relatório da referência registra fontes, parâmetros, deduções e lacunas. [Investigação do PG2](referencia-pg2.md)

O KxMotos usa os princípios de separar apoios, reação e pose de manobra. Os parâmetros do novo solver e os sete perfis da Central são calibrações próprias. O padrão é **Solto**. A configuração **Original** é um perfil de menor intensidade. A reprodução da mola antiga para comparação fica disponível na bancada do editor.

## Física, pose e contatos

- `RiderMolejo` lê chassi, controle, roda dianteira, roda traseira e curso da suspensão após o `FixedUpdate` da moto. Deriva a aceleração linear e as variações de arfagem, rolagem e guinada, com filtragem antes das molas. No ar, remove a contribuição da aceleração da gravidade. Um contato que retorna com velocidade de descida ou compressão rápida da suspensão fornece estímulo de impacto com decaimento. Trocas de moto, respawn, teletransporte e mudanças de ocupação invalidam a amostra anterior.
- `MolejoCorporal` integra estados independentes de pelve, lombar, coluna, peito, clavícula, ombro, braço, cotovelo, pescoço, cabeça, coxa, joelho e tornozelo. Os limites do deslocamento e do vetor angular também limitam a velocidade que empurraria o estado para fora do envelope. A cascata usa parte da resposta da região anterior e cada osso recebe um quaternion calculado no referencial da moto.
- `Rider.LateUpdate` recompõe a pose de apoio e aplica a resposta interpolada. A mesma pose pode ser consultada pelo garupa antes da etapa de agarrar a cintura. O carimbo de quadro impede uma segunda atualização desse piloto. Os pontos medidos do guidão, manetes, pedaleiras, banco e peças da oficina continuam a determinar os contatos.
- A pelve mantém apoio no banco medido. A abertura do joelho é adicionada ao lado seguro do limite medido do tanque. Os pulsos seguem o alvo de cada manopla e o IK de dois ossos conserva o comprimento dos membros. No grau, a protração limitada da escápula reserva flexão no cotovelo. O movimento sutil do tornozelo gira em torno do ponto da sola e respeita os ângulos de apoio das peças.
- O garupa tem aceleração na suspensão ponderada para a traseira, frequência própria e uma instância de molas por ocupante. Usa o banco e as pedaleiras traseiras e mantém o último ponto da cintura no referencial da moto durante a transição para o outro apoio. O ajuste de proximidade das pernas usa os segmentos do piloto.
- As fichas ergonômicas e os perfis de oficina de XJ6F, CB500X, Twister 300, S1000RR, Brutale 1000, Africa Twin e Streetfighter V4 S continuam a informar os alvos. As sete ganharam um multiplicador de resposta corporal por modelo. A ficha e a resposta unitária servem de fallback para novas motos.
- `ChaseCamera` calcula a primeira pessoa a partir de um ponto geométrico no chassi com a ficha da moto. O acompanhamento de guinada é amortecido e inicializado no rumo corrente ao montar a vista, trocar de moto ou dar respawn. A câmera de perseguição mantém o caminho independente que já existia.
- A revisão das imagens em primeira pessoa revelou oclusão causada pela malha do próprio piloto com a câmera em certas posições. `ChaseCameraMalhaFP` cria o recorte a partir dos pesos dos ossos das mãos e antebraços. Somente a renderização local usa esse recorte. O esqueleto conserva a pose e a malha completa nas outras câmeras.

## Central MOLEJO

A Central abre pelo menu de pausa do HUD. Reúne 29 controles, seis perfis predefinidos mais **Personalizado**, edição separada do piloto e do garupa e escopo global ou por moto. A prévia isolada usa o rig real em quatro cenários. Os ajustes persistem em `PlayerPrefs` após salvar. A opção de voltar ao perfil global remove a substituição individual. Alterações ativas são interpoladas nas molas sem reiniciar os estados.

## Rede e desempenho

O pacote v5 mantém a representação prévia e acrescenta uma extensão opcional de 17 bytes com estímulos quantizados e um preset, ou 49 bytes com perfil personalizado. O receptor interpola os estímulos e reconstrói a pose localmente. Pacotes v5 antigos sem extensão usam a aceleração reconstruída a partir dos estados existentes. Jogadores conectados por um host v5 antigo também usam essa reconstrução quando o intermediário descarta a extensão. A compatibilidade com v3/v4 segue a validação de versão que o jogo já aplicava. Nenhum osso é transmitido. O projeto conserva o limite de 15 jogadores da sala.

O solver trabalha a cada passo de física no ocupante local. Ocupantes remotos além do limite de detalhe usam metade dessa frequência com interpolação. Remotos montados fora do enquadramento atualizam a pose de forma escalonada a cerca de 20 Hz. Remotos distantes que ainda estão no enquadramento atualizam perto de 30 Hz em execução a 60 FPS. A frequência cheia tem prioridade para piloto local, ocupantes próximos e pose do piloto que serve de apoio para a garupa. A plataforma móvel usa uma distância menor para reduzir o detalhe. O solver e a pose têm marcadores separados, `KxMotos.MolejoCorporal` e `KxMotos.PoseOcupante`. A amostragem do banco reutiliza seu buffer e a busca do alcance do braço evita criar um array por quadro.

## Reprodução dos ensaios

Use o menu **KxMotos → Molejo → Diagnóstico no Play Mode** para inspecionar o esqueleto, os apoios e a resposta. Para executar a bancada de física no Editor 6000.6.12f1, rode o método estático `KxMotos.KxTesteCorpoSolto.Batch` em batch na cópia de QA ou com o editor desse projeto fechado. Os argumentos `-kxSaida`, `-kxFps`, `-kxMotos`, `-kxFases`, `-kxFotos`, `-kxGarupa`, `-kxFpsVariavel`, `-kxAntigo` e `-kxRemotos` selecionam os cenários. A análise dos CSVs está em `Tools/Molejo/analisar.py`. [Bancada](../../Assets/KxMotos/Editor/KxTesteCorpoSolto.cs)

## Validação da Central

A sessão em Play Mode verificou abertura pelo HUD de pausa, edição em tempo real nos cinco grupos, escolha de perfil, persistência, restauração, prévia do garupa e remoção dos objetos da prévia ao fechar. O teste numérico confirmou efeito mensurável dos 29 controles na cascata e verificou os sete perfis no codec. A revisão final das telas conferiu PC em 1600×900 e área segura simulada em paisagem em 1792×828. [Execução em Unity](../../Logs/Molejo/central/revisao-espacamento.log) · [Teste numérico](../../Logs/Molejo/central/numerico.log) · [PC](../../Logs/Molejo/central/central-pc-revisao.png) · [Área segura em paisagem](../../Logs/Molejo/central/central-paisagem-area-segura-revisao.png)

## Validação do protocolo

O teste em batch na Unity passou pelo codec real v5, leitura de pacotes sem a extensão nova, pacotes truncados, reenvio, troca para garupa e perda de pacote simulada. Com nome de 14 caracteres, mediu 208 bytes no pacote anterior, 225 bytes com preset e 257 bytes com perfil personalizado. O teste levou ao ajuste da capacidade inicial do buffer para 288 bytes. O limite de 15 jogadores foi exercitado em simulação. A sala real com o serviço Relay permanece pendente. [Teste de protocolo](../../Logs/Molejo/rede_batch.log#L393)

## Carga de 15 ocupantes no PC

Com piloto local e 14 remotos recebendo amostras simuladas a 20 Hz, as três séries de parado, grau e quebrão passaram. O P95 do solver agregado ficou abaixo de 0,10 ms por quadro. Com o LOD, o P95 da pose completa passou de 17,10 ms para 14,50 ms no grau e de 16,50 ms para 16,32 ms no quebrão. Houve picos de aproximadamente 20 ms no quebrão apenas para a pose. Sustentar 60 FPS com renderização e restante da cena ainda exige medição em um build de distribuição. [Antes do LOD](../../Logs/Molejo/quinze-ocupantes/desempenho.txt) · [Com LOD](../../Logs/Molejo/quinze-ocupantes-final-validado/desempenho.txt)

## Validação isolada das molas

Os testes em Unity cobriram extremos e perfis, 30/60/90/120 FPS e FPS variável a 100 Hz de física, impacto e recuperação, mudança de perfil sem reinício, reset, entrada inválida, pausa, resposta do garupa e quebrões espelhados. O teste também mediu zero bytes gerenciados alocados em 5.000 passos do solver após a inicialização. [Resultado](../../Logs/Molejo/teste-molas-final/molas.txt)

## Matriz de pilotagem a 60 FPS

As sete motos completaram 21 fases cada na Unity, totalizando 147 séries após a implementação. Foram exercitados marcha lenta, motor desligado, aceleração, frenagem, curvas, irregularidades, ré, grau, quebrão, zerinho, RL, derrapagem, borrachão, saltos e aterrissagens, primeira pessoa, teletransporte, respawn e garupa. O ensaio anterior completo reúne 140 séries e serve de comparação. [Resultados anteriores](../../Logs/Molejo/antes-60/validacao.txt) · [Resultados a 60 FPS](../../Logs/Molejo/depois-60/validacao.txt)

Os máximos de erro nas fases com apoio ativo foram 0,335 mm nos pulsos, 0,526 mm nos pés e 0,407 mm nos apoios da garupa. No grau, a excursão de arfagem do tronco passou de 9,0° para 15,1° na XJ6F e de 2,8° para 9,5° na Ducati. O maior P95 por série foi 0,0192 ms por quadro para as molas e 1,844 ms por quadro para a pose completa, em Editor Windows com Radeon RX 9060 XT. O segundo número inclui o cálculo de ergonomia e IK anterior ao MOLEJO. [Métricas](../../Logs/Molejo/depois-60/destaques.txt)

O limiar aplicado aos pulsos e pés foi 4 mm no P95 e 15 mm no pico, a partir da referência de erro inferior a 1 mm nos apoios constantes. O limiar da garupa foi 18 mm no pico. A matriz também verificou comprimento dos ossos com tolerância de 1 mm, penetração do assento medida com tolerância de 8 mm, ângulo mínimo e eventos de início e fim de cada fase. A maior folga positiva no assento foi 86,7 mm na ré da BMW com os dois pés em apoio no chão. A medição também registrou 86,7 mm no legado nessa situação. [Critérios e análise](../../Tools/Molejo/analisar.py)

[Grau](../../Logs/Molejo/comparacoes/grau.jpg) · [Quebrão](../../Logs/Molejo/comparacoes/quebrao.jpg) · [Garupa](../../Logs/Molejo/comparacoes/garupa.jpg) · [Salto](../../Logs/Molejo/comparacoes/salto.jpg)

## Matriz de taxa de quadros

Em cada taxa adicional, as sete motos passaram por grau, quebrão, salto, primeira pessoa, teletransporte, respawn e garupa. Foram 49 séries por taxa em 30, 90 e 120 FPS e mais 49 com FPS variável. As 196 séries adicionais passaram nos limites da bancada. Somadas às 147 de 60 FPS, foram 343 séries de física, com passo próximo de 10 ms. O FPS é imposto pelo relógio de captura da Unity para exercitar a integração e a pose. O custo de CPU foi medido separadamente com os marcadores do Profiler. [30 FPS](../../Logs/Molejo/depois-30/validacao.txt) · [90 FPS](../../Logs/Molejo/depois-90/validacao.txt) · [120 FPS](../../Logs/Molejo/depois-120/validacao.txt) · [FPS variável](../../Logs/Molejo/depois-variavel/validacao.txt)

Uma rodada de 49 séries após as correções de câmera, da flexão do cotovelo e da inicialização após reset passou nas sete motos. Em grau sustentado, a excursão de flexão do cotovelo ficou entre 1,53° e 2,63° conforme o modelo. [Validação após as correções](../../Logs/Molejo/final-60/validacao.txt)

A captura adicional em primeira pessoa revisou a visibilidade das mangas, do tanque e do painel durante a alternância do quebrão. O recorte segue os pesos da malha dos braços e das mangas. XJ6F, Twister e Africa Twin receberam avanço óptico amortecido de até 10 cm no grau alto, a partir do chassi. As sete motos passaram no ensaio da câmera. [Capturas finais](../../Logs/Molejo/comparacoes/primeira-pessoa.jpg)

## Montar e desmontar com garupa

No teste adicional com o clipe de montaria, o primeiro quadro de pilotagem da BMW, Brutale e Ducati mostrava saltos de 48°, 36° e 36° na cabeça. A passagem de estado zerava o olhar acumulado pelo trecho de pilotagem do clipe. A implementação passou a manter o olhar e o encaixe filtrados ao entrar e sair da montaria, eliminando os três saltos.

Na descida da Twister e da Africa Twin, o hint do joelho direito cruzava o eixo quadril–tornozelo e acelerava a rotação da canela. O IK agora conserva a continuidade do plano de flexão durante o clipe. O maior salto linear nas duas descidas caiu de 148 para 117 mm na Twister e de 261 para 93 mm na Africa Twin. O teste de todas as sete motos ficou com 12 alertas geométricos, ante 16 no legado comparável. Esses 12 alertas restantes ocorrem em regiões já sinalizadas no legado e ainda requerem ajuste dos contatos e das trajetórias dos clipes com garupa. [Legado](../../Logs/Molejo/montar-legado-validado/relatorio.txt) · [Pose contínua](../../Logs/Molejo/montar-continuidade/relatorio.txt)

## Arquivos principais

| Área | Arquivos |
| --- | --- |
| Solver e integração corporal | `MolejoCorporal.cs`, `RiderMolejo.cs`, `Rider.cs`, `RiderPillion.cs`, `RiderOlhar.cs`, `RiderErgonomia.cs`, `RiderPes.cs`, `RiderMontar.cs` |
| Configuração e HUD | `MolejoConfiguracoes.cs`, `Hud.cs`, `HudMolejo.cs`, `HudMolejoPrevia.cs` |
| Câmera e recorte de renderização | `ChaseCamera.cs`, `ChaseCameraMalhaFP.cs` |
| Rede | `RiderNet.cs`, `KxOnline.cs`, `KxOnlineTesteMolejo.cs` |
| Ferramentas de editor e análise | `KxDiagnosticoMolejo.cs`, `KxTesteCorpoSolto.cs`, `KxTesteMolejoCorporal.cs`, `KxTesteCentralMolejo.cs`, `Tools/Molejo/analisar.py` |

## Escopo da validação

A matriz cobre as manobras acionáveis no KxMotos. Variantes com uma ou nenhuma mão, mão no chão, pés sobre o tanque e piloto em pé sobre o banco exigem canais de manobra próprios. O projeto de entrada não os expunha nos controles de pilotagem. A verificação de contato contra cada peça de oficina e roupa possível exigiria uma matriz adicional de combinações. O benchmark cobre os rigs e as peças carregadas por suas configurações de teste.

O teste em aparelho iOS e o tráfego em sala Relay real permanecem pendentes. A comparação visual com o Projeto Grau 2 ficou limitada às referências públicas que abriram e aos arquivos técnicos recuperados. [Referências e condições da análise](referencia-pg2.md)
