# Ergonomia do Motoca Loco

A calibração cobre as sete motos selecionáveis em `KxGame`. XJ6F, CB500X, CB 300F Twister, S1000 RR, Brutale, Africa Twin e Streetfighter V4 S usam o mesmo esqueleto e têm ajustes próprios para o banco, os joelhos, as pedaleiras e o guidão.

## Ajustes aplicados

- O quadril acompanha o perfil do banco e recebe uma parcela menor da inclinação do tronco. O ajuste final de altura recalcula as pernas mantendo o alvo de cada pé. Em baixa velocidade, o jogo só transfere uma sola da pedaleira para a pista quando o esqueleto alcança o chão.
- A posição dos joelhos foi calibrada com a malha deformada da calça em relação aos componentes de cada moto. Os deslizamentos medidos do calçado ocorrem ao longo da pedaleira. Na Twister, o tênis direito também gira sobre esse apoio para melhorar a folga do acionamento.
- As manoplas da XJ6F, S1000 RR e Africa Twin têm centros, raios e eixos medidos em cortes da malha no Blender. Os marcadores ficam sob o pivô de direção. As outras fichas já usam pontos das manoplas medidos nas respectivas montagens.
- O solver lê o comprimento das falanges distais na própria pele do Motoca Loco. Os dedos usam os pontos do manete articulado daquele quadro. O início do curso visual do manete coincide com o fim da aproximação dos dedos. O comando de frenagem e a física continuam usando a entrada do jogo.
- O retrovisor de fábrica da Twister e o retrovisor clássico da Streetfighter recebem giros medidos em torno dos respectivos suportes. A transformação mantém o pivô no suporte, preserva os materiais e acompanha o guidão. O lado é calculado pela posição real da malha, incluindo peças sob escala espelhada.

## Reproduzir as medições

Rode o ensaio em uma cópia do projeto na Unity 6000.6.12f1. O Play Mode usa `MotoController`, `Rider`, as montagens do jogo e a física real. O roteiro aplica comandos de parada, aceleração, curva para os dois lados, frenagem parcial e total, embreagem e retomada. O exportador grava as malhas avaliadas e a pose do esqueleto no referencial do chassi.

```powershell
Unity.exe -batchmode -nographics -projectPath <copia_QA> -executeMethod KxMotos.EditorTools.KxTestePilotoVivo.Batch -kxRigMotoca -kxSaida <capturas> -logFile <log>
blender -b --factory-startup --python-exit-code 7 -P ArtSources/KxBlender/Anatomia/bancada_motoca.py -- <capturas> <bancada.blend>
blender -b --factory-startup --python-exit-code 7 -P ArtSources/KxBlender/Anatomia/auditar_motoca.py -- <capturas> <capturas/MotocaLoko_bind.json> <intersecoes.csv>
Unity.exe -batchmode -nographics -projectPath <copia_QA> -executeMethod KxMotos.EditorTools.KxTesteErgonomia.Batch -logFile <log_estresse>
```

A bancada traz uma cena por motocicleta e abre na amostra de aceleração. Use os marcadores da linha do tempo para alternar as poses. O objeto **Motoca Loco · esqueleto** pode ser exibido pelo Outliner. A planilha de equivalência da bancada mede a diferença máxima entre os vértices deformados no Blender e os capturados na Unity. A auditoria de interseções cruza triângulos das duas malhas e registra a região do corpo e a peça envolvida. Contatos de pele, tecido ou sola contra superfícies de apoio também aparecem no CSV e devem ser interpretados com a vista da pose.

A captura registra a geometria e os pesos do jogo. Os materiais de inspeção da bancada usam cores sólidas para facilitar a leitura do contato.

## Resultados da validação

O percurso registrou 56 poses, oito por motocicleta. Os dois manetes estavam vinculados à geometria em todas as amostras. O maior resíduo da correção de altura calculada contra a superfície de apoio do banco foi de 0,8 mm.

A comparação Blender–Unity obteve desvio máximo de 0,02 mm na pele. A matriz de estresse aprovou os 948 pares de membros e percorreu 97 trocas de peças. Ela apontou três casos de acelerador sem malha articulada independente, na XJ6F, na S1000 RR e na Africa Twin.

A auditoria final encontrou zero cruzamentos da pele com os retrovisores recalibrados da Twister e da Streetfighter nas amostras do percurso. O CSV registra cruzamentos localizados em outras peças e permite conferir cada região no quadro correspondente.

- [Bancada Blender](../ArtSources/KxBlender/Anatomia/Motoca_Loco_Ergonomia.blend)
- [Vistas de frenagem](../Logs/MotocaErgonomia/vistas_frenagem.png)
- [Medições do Play Mode](../Logs/MotocaErgonomia/play_mode.csv)
- [Equivalência da malha deformada](../Logs/MotocaErgonomia/Blender_versus_Unity.csv)
- [Matriz de alcance](../Logs/MotocaErgonomia/matriz_de_alcance.csv)
- [Interseções de superfície](../Logs/MotocaErgonomia/intersecoes.csv)
