# Suspensão e desgaste de rua

As seis motos usam suspensão com compressão e retorno, resposta de direção mais rápida e desgaste persistente da traseira. A geometria dos modelos define onde a rabeta realmente toca o chão. O desgaste avança até a parte traseira do banco e revela sua espuma.

## Referência confirmada

Referência fornecida pelo usuário: `C:\Users\kx\Desktop\ProjetoGrau2_APK\extraido\ExportedProject`. A exportação contém propriedades dos materiais, mas o corpo do shader de dano é um placeholder do exportador. Não foi copiado para o jogo.

Biblioteca ARM64 analisada: `ProjetoGrau2_IL2CPP/libil2cpp.so`, SHA-256 `9e6d77ac3ae48f1f3773e6fc6799830d86467c069dbe39b84a546c5492bf13b4`.

- `AtlasBikeIntegration.ParaBarroDanificavel.GastarCarenagem`, RVA `0x2CC7FE8`: incrementa o desgaste pela distância raspada, com base de 250 m e lentidão crescente de 1 até 3 vezes. A fórmula é `g += metros / (250 * (1 + 2 * clamp01(g)))`, limitada a 1. Seis casos foram executados no código ARM64 com Unicorn, substituindo somente metadados, getters geométricos e chamadas de Unity/renderização. Resultado reproduzível em `Tools/AnalisePG2/golden_desgaste_arm64.json`.
- O original avança o plano/ponto de apoio, fecha a seção cortada em colunas e distingue miolo de plástico e espuma. Usa 48 colunas na configuração recuperada. O ângulo máximo padrão de 117° não serve igualmente para nossos modelos: a esportiva tem uma traseira muito mais curta.
- Suspensão do controlador ABP: `calculateSuspensionParams`, RVA `0x2DE5CA8`, e `AddSuspension`, RVA `0x2DE5DE4`. Há compressão dianteira/traseira e força de mola/amortecimento. `AshVP.AshSuspension` também existe na exportação, mas é outro controlador.

## Implementação e calibração

`MotoSuspensao` mede o solo no entre-eixos real, calcula molas em SI a partir de frequência/massa apoiada e aplica amortecimento distinto na compressão e no retorno. O batente endurece no último quinto do curso. A frente deixa de apoiar durante o grau. A antiga compensação visual anulava o deslocamento vertical do chassi; agora a carroceria se move e os eixos compensam esse curso para manter os pneus sobre a rua. `MotoCursoVisual` acompanha o garfo inferior, peças de roda e balança identificáveis; a BMW também usa os ossos originais disponíveis. Isso continua sendo uma simulação com raycasts e arfagem visual, não um sistema completo de juntas e chassi livre.

| Moto | Frente / traseira (Hz) | Curso frente / traseira (m) | Resposta da direção |
| --- | --- | --- | --- |
| XJ6F | 1,95 / 2,05 | 0,14 / 0,15 | 1,10 |
| CG 125 | 1,85 / 1,95 | 0,16 / 0,16 | 1,14 |
| PCX | 2,00 / 2,10 | 0,13 / 0,14 | 1,08 |
| CB500X | 1,80 / 1,90 | 0,18 / 0,18 | 1,08 |
| Twister 300 | 2,00 / 2,10 | 0,14 / 0,15 | 1,12 |
| S1000 RR | 2,15 / 2,25 | 0,13 / 0,14 | 1,13 |

Esses números são calibrações de jogo; não são medições de fábrica nem parâmetros supostamente recuperados do APK. A direção conserva o raio/tabela PG2 em regime e acelera sua transição. O amortecimento relativo é 0,50 na compressão e 0,68 no retorno; a arfagem usa mola analítica de amortecimento 0,60, sem depender da taxa de quadros.

`RabetaDesgastavel` mede os vértices das peças traseiras e do banco, acumula apenas contato real em movimento a partir de 5 km/h e persiste por moto em `kx_rabeta_gasta_N`. Reset, troca de moto, guardar e voltar para a rua preservam o desgaste. `REPARAR RABETA`, na oficina, restaura a traseira e o banco sem remover os mods.

`CorteRabeta` corta as malhas de instância por um plano. Conserva materiais, UVs, normais, tangentes, bindposes e pesos dos ossos, inclusive dos novos vértices. Não altera os arquivos importados nem troca materiais por um shader incompleto. Piloto e pneus ficam fora do corte. Peças isoladas usam seções de 48 colunas; `TampaRabeta` une a seção da carenagem e do banco em 64 colunas para fechar também o vão entre renderers separados. Bancos sem miolo recebem 6,5 cm de espuma sob a capa, adaptados à seção oblíqua; essa espessura é uma calibração própria. O limite que exclui o suporte da placa não exclui a parte inferior do banco. O plástico tem acabamento fosco e a espuma tem textura procedural de poros. Os materiais URP existentes participam também das sombras. A reconstrução é limitada a aproximadamente 8 Hz enquanto o desgaste evolui; buffers são reutilizados e pesos temporários usam memória nativa.

O apoio físico é recalculado com o curso da suspensão. Nas motos curtas, o banco pode encostar além de 117°; há reação adicional do freio traseiro acima de 105° para recuperar esse apoio. O núcleo numérico PG2 permanece separado. Insistir por 2,5 s com acelerador alto sem oposição do freio/corpo ainda pode causar queda.

O online envia desgaste, deslocamento e arfagem em uma extensão opcional no fim do pacote v3. Os leitores novos aceitam pacotes antigos sem esses campos; leitores antigos ignoram a extensão. Um host antigo que reserialize pacotes não repassa os campos novos. O estado remoto não escreve nas preferências locais.

## Correções a partir das imagens do usuário

Na XJ, o paralama integra uma malha grande junto de peças altas do garfo. A animação agora aplica o curso aos vértices inferiores e preserva os superiores. O arco do paralama recebe folga geométrica sobre o pneu real. No ensaio com curso visual de ±8 cm, curvas de ±45° e grau de 0 a 155°, a menor folga amostrada na coroa do paralama foi 2,086 cm. O sensor geométrico desse ensaio cobre a XJ; não representa uma medição automática dos paralamas dos demais modelos.

O olhar usava a projeção horizontal da frente do `LeanPivot`, que zera na vertical e inverte depois de 90°. Usa agora o rumo do chassi, com uma única correção limitada a −50..55°, repartida entre pescoço e cabeça e com velocidade limitada. O encaixe longitudinal do tronco é limitado a −8..68° e o contrapeso lateral da coluna a ±32°. A escápula pode avançar até 5,5 cm quando o pulso estiver fora do alcance, mantendo o comprimento dos braços e a geometria já calibrada das mãos/dedos.

O ensaio de pose com os seis modelos mediu menos de 24° de correção local na cabeça e 35° no pescoço, transições menores que 1,7° por quadro a 30 FPS e mãos sobre os alvos das manoplas. `Tools/AnalisePG2/KxConferenciaPoseLocal.cs` reproduz esse ensaio em cópia isolada. As capturas controlam a pose; não são gravação de uma partida manual. Ao atualizar scripts com o Play aberto, sair e entrar no Play recarrega o encaixe das peças novas.

## Validação reproduzível

Executar numa cópia isolada com Unity 6000.6.12f1:

```powershell
Unity.exe -batchmode -nographics -projectPath "COPIA" -executeMethod KxMotos.KxTesteRua.Batch -quit -logFile "COPIA\Logs\rua.log"
Unity.exe -batchmode -nographics -projectPath "COPIA" -executeMethod KxMotos.KxTesteGrau.Batch -quit -logFile "COPIA\Logs\grau.log"
Unity.exe -batchmode -nographics -projectPath "COPIA" -executeMethod KxMotos.KxTesteMolejo.Batch -quit -logFile "COPIA\Logs\molejo.log"
python Tools/AnalisePG2/golden_desgaste_arm64.py "CAMINHO\libil2cpp.so" "resultado.json"
```

O ensaio visual `Tools/AnalisePG2/KxConferenciaRuaLocal.cs` deve ser copiado para `Assets` **somente na cópia isolada**. Executar `KxConferenciaRuaLocal.Batch` com `-batchmode -force-d3d11`, sem `-quit` e sem `-nographics`. Usa produto e preferências próprios. Monta os seis modelos reais, assenta suas molas, aplica impulso vertical, captura estados nova/meia/banco e verifica reset, salvamento e reparo. Depois verifica ausência de desgaste no ar, sem contato e parado; força contato controlado a 10 m/s durante 1,5 s. Essa parte isola o sistema de contato; não representa uma partida manual. Resultados e imagens ficam em `Logs/rua_visual`.

O ensaio de impulso inicial mediu cerca de 2,6–2,9 cm de movimento visível, com eixos a menos de 7 mm de sua altura de repouso. Isso mede esse impulso específico, não o curso máximo. Todas as seis seções finais de banco apresentaram espuma. Não substitui uma avaliação manual de sensação no aparelho, especialmente desempenho de iPhone.
