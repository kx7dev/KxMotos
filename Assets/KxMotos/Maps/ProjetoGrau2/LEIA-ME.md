# Mapa Projeto Grau 2 no KxMotos

Uso autorizado pela Insanity Group (confirmado pelo kx em 06/12/2026). Origem: `com.InsanityGroup.ProjetoGrau2`,
extraído com AssetRipper (`Desktop/ProjetoGrau2_APK/extraido/ExportedProject`, cena `level2`).

## O que foi importado

Só o cenário da cena `level2`, com os GUIDs originais (as referências entre malhas, materiais e texturas continuam valendo):

| Raiz original | Conteúdo |
|---|---|
| `--- MUNDO ---` | terreno, ruas, quarteirões, favela, praia, mar, vegetação, postes, decoração |
| `--- ILUMINACAO ---` | sol (só para assar luz), light probes, reflection probes |
| `--- TAMPAS DO CHAO (limbo) ---` | colisores que tampam buracos do chão |
| `GALPAO DO TIO`, `Galpao da rua do futebol`, `Patio do Leilao` | construções avulsas |

Ficaram de fora: sistemas e missões, tráfego (RTC), personagens, veículos (RCCP), câmeras, interface,
anúncios. Todos os scripts (MonoBehaviour) foram removidos: o código do jogo original não veio no APK
(IL2CPP) e nenhum é necessário para o cenário. As faixas de tráfego foram usadas só para gerar os pontos de rua.

Pastas:

- `Cena/KxMapa_ProjetoGrau2.unity`: a cena do mapa (coordenadas e escala originais).
- `Material/`, `Texture2D/`, `Mesh/`: assets originais.
- `MeshSeparada/`: malhas separadas das "Combined Mesh" do build (ver abaixo).
- `Reflexos/`: reflection probes assados de novo no KxMotos.
- `Shaders/`: mar e espuma da praia recriados em URP.
- `Iluminacao/`: Lighting Settings original e céu da cena.
- `Assets/KxMotos/Resources/Mapas/`: pontos de rua, sol, minimapa.

## Problemas encontrados e correções

1. **Malhas combinadas do build.** 956 objetos apontavam para pedaços de 22 "Combined Mesh (root: scene)"
   (static batching já aplicado no APK, vértices em coordenadas do mundo). Separei cada pedaço numa malha
   própria no espaço local do objeto. Em 464 casos a malha original existia (usada pelo colisor) e foi
   reaproveitada; as outras foram extraídas. As combinadas que sobraram foram apagadas.
2. **Shaders.** O AssetRipper exporta shaders só como "casca". Os materiais que usavam URP Lit/Unlit
   foram religados aos shaders reais do URP 17.6. Os dois shaders próprios do mar (`Atlas/Mar/...`)
   não têm código no APK: recriei (`KxMotos/Mapa/Mar` e `KxMotos/Mapa/EspumaPraia`) usando as mesmas
   texturas e propriedades. O visual do mar é aproximado, não idêntico.
3. **Concave Mesh Collider em Rigidbody dinâmico.** Cones/caixa soltos viraram colisor convexo; cancelas
   e portões (que eram animados por script) ficaram cinemáticos. A geometria do cenário não foi alterada.
4. **Iluminação.** O lightmap original não é recuperável (o índice de lightmap de cada objeto fica no
   LightingData do build, que o AssetRipper não exporta). O mapa usa o sol em tempo real do KxMotos,
   virado na direção do sol original, mais céu, light probes do KxMotos e os reflection probes reassados.
5. **Texturas.** PC: tamanho original (até 2048), DXT/BC. iPhone: metade da resolução (256 a 1024),
   ASTC 6x6, com mipmap streaming (`Editor/KxMapaTexturasImport.cs`).

## Como o jogo usa o mapa

- `Scripts/KxMapas.cs`: o `KxGame` chama `KxMapas.Montar` no lugar do `CityBuilder` quando o mapa escolhido
  é o Projeto Grau 2. A cena do mapa é carregada por cima (aditiva); moto, piloto, garupa, câmera, HUD,
  controles, sons e online são os mesmos de sempre. A física fica pausada até o chão carregar.
- Nascer / "voltar para a rua": 7.562 pontos tirados das 64 faixas de tráfego do mapa, ajustados ao chão.
- Menu de pausa: botão **MAPA** (toque duas vezes para trocar; o mundo recarrega).
- Online: a sala guarda o mapa de quem criou. Quem entra com outro mapa troca e entra de novo sozinho.
- Minimapa: vista de cima gerada no editor.

## Ferramentas

Menu `KxMotos > Mapa Projeto Grau 2`:
- **Preparar mapa (tudo)**: separa malhas, materiais, colisores, estático, reflexos, minimapa, Build Settings.
  Pode rodar de novo. Relatório em `Logs/KxMapaProjetoGrau2.txt`.
- **Assar reflexos**, **Gerar minimapa**, **Tirar fotos de conferência** (`Logs/KxMapaFoto_*.png`).

Reimportar do zero: `Tools/ImportarMapaPG2/extract.py` e `dados.py` (Python 3), depois "Preparar mapa (tudo)".

## O que falta / limitações

- Garagens e oficinas do KxMotos só existem na cidade de código (no Projeto Grau 2 o painel de garagem não aparece).
- Rotas do GPS e nomes de rua no mapa grande também são só da cidade de código.
- Sem lightmap assado. Dá para assar no KxMotos (Window > Rendering > Lighting > Generate), mas leva tempo e
  aumenta o build; teste antes no PC.
- Occlusion culling não foi calculado (a cena é carregada por cima da principal; o Unity só usa a oclusão da
  cena ativa). LOD Groups originais (637) e fog do jogo seguram o desempenho.
