# Favela da Mineradora

A Mineradora faz parte do mapa **Bairro KX** (*Projeto Grau 2*). A entrada fica a leste do anel viário, na altura de Z = −200 m. No Unity, abra a cena principal `SampleScene`, selecione Bairro KX e dê Play.

- **PC** — pressione **F8** enquanto estiver com a moto fora da garagem para ir à entrada, virado para a subida.
- **Controles por toque** — procure **Garagem Favela (teste)** no mapa e retire a moto na garagem, na base do acesso.

## Arquivos da integração

- A cena `KxMapa_ProjetoGrau2.unity` contém a região sob `KxFavela_Mineradora`: as células do modelo, o terreno, os muros de arrimo, a rua de acesso, a rua de cima e os colisores. Os modelos, materiais URP e texturas ficam em `Assets/KxMotos/Maps/Favelas/Mineradora`.
- **Terreno.** O morro não entra na área construída. Dentro dela o chão é pavimentado (`KxFavela_ChaoPavimentado`, concreto CC0) e fica sempre abaixo de qualquer piso num raio de 2 m. Os becos sem peça viram rampas entre as ruas vizinhas. Os desníveis entre pisos e a base das casas da beirada ganham muros de arrimo (`KxFavela_Arrimo`, reboco CC0). Fora da área, o morro de grama encosta na borda, sobe no máximo 0,6 m por metro a partir dela e desce até o chão do mapa.
- **Entrada.** A rua de acesso sai da borda do anel viário (medida na cena) e chega em asfalto contínuo, sem degrau, ao começo da rua da favela. Ela tem calçada de concreto dos dois lados e passa num vale aberto: o morro sobe a 0,3 m por metro a partir da calçada.
- **Rua de cima.** Continua a rua principal onde ela terminava no morro (borda sul, cota 33,5), contorna a UPP por fora e sobe pelo leste até a praça da rua alta (cota 70,9). Tem 7 m de largura e rampa média de cerca de 16%.
- As lajes `basevb9` do pacote (encostas inclinadas de 57 m que dependiam do terreno do GTA) não são exportadas.
- A região usa 39 células de renderização. O importador gera Mesh LOD para as células compatíveis e usa ASTC 6×6 nas texturas do iOS. A colisão vem das malhas próprias das células, da rampa e do terreno.
- O minimapa usa os albedos dos materiais para manter a leitura das ruas. Os 13 pontos de iluminação entram no ciclo de dia e noite por `Resources/Mapas/ProjetoGrau2_postes_favela.txt`.
- Os modelos vieram do pacote fornecido pelo proprietário. O terreno e o acesso foram gerados para o KxMotos. Os créditos dos materiais CC0 usados nas substituições estão em `Assets/KxMotos/CREDITOS.txt`.

## Regeneração e testes

Use uma cópia de QA com Unity 6000.6.12f1. Cada método pode ser chamado com `-batchmode -projectPath <cópia> -executeMethod <método> -logFile <arquivo>`.

| Método no namespace `KxMotos.EditorTools` | Resultado |
| --- | --- |
| `KxFavelaFerramentas.Batch` | Importa e monta a favela na **cena base anterior à integração**. Com `-kxSoMontar`, reaproveita a importação e os materiais. |
| `KxFavelaFerramentas.Remontar` | Refaz a favela **na cena já integrada**: devolve ao mapa o chão original recortado, apaga `KxFavela_Mineradora`, reimporta o FBX e monta de novo. Depois mede a grama 3D e gera o minimapa. |
| `KxFotosFavela.Batch` | Tira fotos com o jogo rodando nos pontos dos prints 01 a 09 (`-kxSaida`, `-kxHora`). |
| `KxMapaProjetoGrau2.SoMinimapa` | Gera o minimapa da cena salva. Também está no menu **KxMotos → Mapa Projeto Grau 2 → Gerar minimapa**. |
| `KxTesteFavela.Batch` | Faz o percurso da garagem até a rua junto à quadra. Com `-kxAlto`, vai até a praça alta pela rua de cima. Registra a rota, as fotos e o resultado em `Logs/Visual/favela_teste`. |
| `KxTesteGaragens.Batch` | Confere retirada, estacionamento e aceleração das motos. |
| `KxAuditoriaVegetacao.Batch` | Confere a vegetação ativa e se há colisores de plantas sem modelo por perto. |

No Play Mode de QA, a moto saiu da garagem e chegou à rua junto à quadra em 58 s, após 217 m de percurso, sem quedas nem reposicionamento. A configuração de importação para iOS está no projeto. A condução foi verificada no editor para Windows.

### Regenerar depois de mudar a geração

1. Rode `blender -b mineradora.blend -P Tools/Favela/blender_exportar.py -- <pasta>`. Ele gera o FBX, o `celulas.json` e o `terreno.json`, sem as peças de `blender_exportar_regras.EXCLUIR`.
2. Rode `blender -b mineradora.blend -P Tools/Favela/blender_terreno.py -- <pasta>/terreno.json`. Ele grava o piso, o teto e o piso mínimo (sub-amostra de 0,5 m) e chama o `terreno_favela.py`, que grava `area`, `chao` e `muros`. Para ajustar só as regras do chão e dos muros, rode `python Tools/Favela/terreno_favela.py <terreno.json>`, sem o Blender.
3. Copie para `Assets/KxMotos/Maps/Favelas/Mineradora` **somente** o `kx_favela_mineradora.fbx`, o `celulas.json` e o `terreno.json`. Não copie a pasta `Texturas` da exportação: ela traz de volta texturas de terceiros que foram retiradas.
4. Em uma cópia de QA, rode `KxFavelaFerramentas.Remontar` e depois `KxTesteFavela.Batch` (com e sem `-kxAlto`).
