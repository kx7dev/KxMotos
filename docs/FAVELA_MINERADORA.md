# Favela da Mineradora

A Mineradora faz parte do mapa **Bairro KX** (*Projeto Grau 2*). A entrada fica a leste do anel viário, na altura de Z = −200 m. No Unity, abra a cena principal `SampleScene`, selecione Bairro KX e dê Play.

- **PC** — pressione **F8** enquanto estiver com a moto fora da garagem para ir à entrada, virado para a subida.
- **Controles por toque** — procure **Garagem Favela (teste)** no mapa e retire a moto na garagem, na base do acesso.

## Arquivos da integração

- A cena `KxMapa_ProjetoGrau2.unity` contém a região sob `KxFavela_Mineradora`, incluindo o terreno, a rampa e os colisores. Os modelos, materiais URP e texturas ficam em `Assets/KxMotos/Maps/Favelas/Mineradora`.
- A região usa 39 células de renderização. O importador gera Mesh LOD para as células compatíveis e usa ASTC 6×6 nas texturas do iOS. A colisão vem das malhas próprias das células, da rampa e do terreno.
- O minimapa usa os albedos dos materiais para manter a leitura das ruas. Os 13 pontos de iluminação entram no ciclo de dia e noite por `Resources/Mapas/ProjetoGrau2_postes_favela.txt`.
- Os modelos vieram do pacote fornecido pelo proprietário. O terreno e o acesso foram gerados para o KxMotos. Os créditos dos materiais CC0 usados nas substituições estão em `Assets/KxMotos/CREDITOS.txt`.

## Regeneração e testes

Use uma cópia de QA com Unity 6000.6.12f1. Cada método pode ser chamado com `-batchmode -projectPath <cópia> -executeMethod <método> -logFile <arquivo>`.

| Método no namespace `KxMotos.EditorTools` | Resultado |
| --- | --- |
| `KxFavelaFerramentas.Batch` | Importa e monta a favela na **cena base anterior à integração**. Com `-kxSoMontar`, reaproveita a importação e os materiais. |
| `KxMapaProjetoGrau2.SoMinimapa` | Gera o minimapa da cena salva. Também está no menu **KxMotos → Mapa Projeto Grau 2 → Gerar minimapa**. |
| `KxTesteFavela.Batch` | Faz o percurso da garagem até a rua junto à quadra. Registra a rota, as fotos e o resultado em `Logs/Visual/favela_teste`. |
| `KxTesteGaragens.Batch` | Confere retirada, estacionamento e aceleração das motos. |
| `KxAuditoriaVegetacao.Batch` | Confere a vegetação ativa e se há colisores de plantas sem modelo por perto. |

No Play Mode de QA, a moto saiu da garagem e chegou à rua junto à quadra em 58 s, após 217 m de percurso, sem quedas nem reposicionamento. A configuração de importação para iOS está no projeto. A condução foi verificada no editor para Windows.
