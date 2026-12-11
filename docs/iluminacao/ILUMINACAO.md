# Iluminação das motos (farol, DRL, setas, alerta, lanterna, freio, curva, placa)

Reconstruída em 2026-12-11 sobre a base de 2026-12-10. Pesquisa: `ArtSources/Iluminacao/referencias.md` e
`referencias_20261211.md` (fotos e fontes, separando confirmado de deduzido). Andamento: `PROGRESSO_20261211.md`.

## Como funciona

| Parte | Onde | O que faz |
|---|---|---|
| Perfil de cada moto | `Resources/Optica/Perfis/luz_N.asset` (`KxPerfilLuz`) | geração, cores, fachos, DRL, setas, sequência, parada de emergência, cancelamento, luz de curva e o que a oficina oferece. Editável no Inspector |
| Lentes | `Resources/Optica/lampMM_*.asset` + `lampadas.json` | a lente do próprio modelo, com a posição em mm da lâmpada. Seta da S1000RR e módulos de curva da Africa Twin são projetados sobre a carcaça |
| Interior | `Art/Iluminacao/Shader/` | refletores, LEDs, lâmpadas e guias em 3D, um desenho por conjunto; cada LED de seta é um segmento |
| Luzes e conjuntos | `Scripts/KxIluminacaoMoto.cs` | canais, inércia da lâmpada, DRL, luz de curva, partida, facho com fotometria, orçamento de luzes |
| Comportamento | `Scripts/KxMotoEletronica.cs` | setas, alerta, cancelamento, alto, lampejo, freio, parada de emergência, relógio do pisca, rede |
| Oficina | `MotoMontagem` + `KxKitsLuz` | 4 categorias de luz na aba LUZES; mesma prévia, gravação e envio das peças |

## Prioridades

Parada de emergência > alerta > seta. Com o alerta ligado a seta do punho não faz nada; ao desligar, volta a seta que estava.
O alerta funciona com a moto desligada; a seta não. Lampejo acende só o alto. O alto soma ao baixo. O freio soma à lanterna e
não apaga a seta. Luz de curva só com o farol baixo aceso, andando, com as rodas no chão e sem empinar.

## Comandos

Vírgula e ponto = setas. **Y** = alerta (troca na pausa, em CONTROLES; tecla já usada é recusada). Vírgula + ponto também liga
o alerta. J = alto, K segurada = lampejo. Na tela: botão do triângulo acima de MODO, no velocímetro.

## Cada moto

| Moto (geração) | Farol | DRL / posição | Setas | Traseira | Extras de fábrica |
|---|---|---|---|---|---|
| XJ6 2010-16 | halógeno H4, cuba redonda | lâmpada no nicho de cima | lâmpada | lâmpada 5/21 W | — |
| CB500X 2019-21 | LED: faixa do baixo em cima, "U" do alto embaixo | abas azuladas | LED Honda | guia em V + LEDs | setas rápidas na freada forte ≥ 50 km/h |
| CB 300F Twister 2023 | LED: dois refletores largos (baixo), duas cubas (alto) | setas dianteiras semiacesas | LED Honda | oval, LEDs 4-5-4 | — |
| S1000RR 2019-22 | um elemento redondo por lado | guia em "L" por fora e por baixo | nos retrovisores | junto das setas | freio pisca > 50 km/h e alerta < 15 km/h; cancelamento "conforto" |
| Brutale 1000 Serie Oro 2019-20 | refletores canelados, friso vermelho pintado | anel com dois cortes | 6 LEDs | contorno vermelho contínuo, âmbar por baixo | luz de curva |
| Africa Twin standard 2020-23 | duplo LED | arco, automático (dia DRL, noite posição) | LED Honda | "T" de posição + blocos de freio | setas rápidas na freada forte |
| Streetfighter V4 S 2020-22 | dois módulos por lado | "V", some com o baixo aceso | 15 LEDs | arco + 18 LEDs | — |

Nenhuma tem seta sequencial nem animação ao ligar de fábrica (nenhuma fonte confirmou): as duas coisas só existem na oficina.

## Oficina (aba LUZES)

| | Farol | Setas | Lanterna | Ao ligar |
|---|---|---|---|---|
| XJ6 | lâmpada de LED, projetor com DRL | LED, sequenciais, sequenciais com DRL | LED, integrada, fumê | — |
| CB500X | fumê | sequenciais, com DRL | integrada, fumê | suave, varredura |
| Twister | fumê | sequenciais, com DRL | integrada, fumê | — |
| S1000RR | fumê | sequenciais | fumê | suave, varredura |
| Brutale, Streetfighter | fumê | sequenciais, com DRL | fumê | suave, varredura |
| Africa Twin | luz de curva de 3 estágios, fumê | sequenciais, com DRL | integrada, fumê | suave, varredura |

O conjunto de farol pede a frente original e o de lanterna pede a rabeta original; sem elas a oficina avisa. A prévia mostra a
luz funcionando com a moto desligada.

## Rede

Um byte no pacote de estado: seta ou alerta, alto, lampejo, farol e a fase do pisca em oitavos (versão antiga manda 0 e
continua funcionando). O conjunto instalado vai na configuração da moto, confiável e reenviada a quem entra depois. Dois
segundos sem pacote apagam piscas, lampejo e freio do amigo. Quem está em versão anterior não entende uma moto com conjunto de
luz da oficina: vê a moto sem as personalizações.

## Refazer / testar (sempre na cópia de QA)

1. Moto nova: lente em `KxOpticaMedir.Lista`, `KxOpticaMedir.Batch -kxMotos N`; perfil em `Editor/KxPerfisLuz.cs` (menu
   KxMotos > Iluminação). Lente sobre a carcaça: `P(...)` na mesma lista, `-kxSoProjetadas` refaz só elas.
2. Aparência: `KxTesteIluminacao.Batch [-kxMotos N] [-kxCenas ...] [-kxMulti 1]`.
3. Funcionamento e conjuntos: `KxTesteLuzKits.Batch [-kxMotos N] [-kxSemFotos]` (só em cópia `-QA`, porque grava escolhas).
4. Shader para iPhone e PC: `KxValidarShaderRealista.Batch`.

Armadilhas: peça em escala 100 faz `normalized` zerar; fotografar em `RenderTextureFormat.DefaultHDR`; `kx_optica.mat` aponta
para o GUID do shader do projeto; um `Fundo()` mais raso que o refletor tapa o refletor inteiro.
