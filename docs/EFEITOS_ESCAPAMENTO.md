# Ponteiras, props and bangs, Athlon e raspagem

## Origem dos efeitos

As seis ponteiras foram conferidas nas malhas normalizadas do jogo e em vistas aproximadas. A detecção anterior tratava nós de renderers já visitados/desativados como locators; na CB500X o emissor terminava perto da origem do modelo, quase no piso. Na BMW escolhia o último osso do trajeto do escape, cerca de 24 cm atrás da boca usada pela ficha. A direção automática também cortava a componente vertical, ignorando ponteiras inclinadas para cima.

As fichas preservam agora os pontos conferidos, sem esse override automático. CG, Twister e XJ tiveram o centro corrigido visualmente; a PCX conserva o centro já alinhado. A CB500X emite pelas duas saídas. Os números são calibrações dos assets deste projeto, não medições de motocicletas reais.

| Modelo | Centro principal no LeanPivot (m) | Segunda boca |
| --- | --- | --- |
| XJ6F | 0,1442; 0,2871; −0,4225 | — |
| CG 125 | 0,1214; 0,3898; −0,8795 | — |
| PCX | 0,1610; 0,4010; −0,9070 | — |
| CB500X | 0,2367; 0,4768; −0,7826 | 0,2443; 0,5219; −0,7613 |
| Twister | 0,2203; 0,4243; −0,5649 | — |
| S1000 RR | 0,2407; 0,6028; −0,7777 | — |

`ExhaustFx.Encaixar` prende a pose ao renderer ou osso dominante mais próximo da ponteira. O GameObject do efeito permanece no LeanPivot para sobreviver à troca de moto; a referência é refeita no encaixe seguinte. Isso permite acompanhar suspensão, inclinação e grau sem deixar o emissor para trás.

## Chama e clarão

A primeira versão pequena foi ampliada conforme o retorno do usuário. A chama usa quatro planos curvos subdivididos, atlas procedural de oito instantes e línguas secundárias, com núcleo claro/azulado e bordas alaranjadas. O comprimento principal fica aproximadamente entre 8 e 32 cm conforme a força; estalos fracos de fábrica usam 7 cm. Os pulsos duram cerca de 75–115 ms e permanecem presos à boca. São calibrações visuais, não um modelo termodinâmico.

Há um clarão curto na ponteira, sem sombras, com alcance máximo de 28 cm. Um raio mede o piso e reduz o alcance para menos de 70% da distância da luz ao chão; a luz apaga quando a ponteira está muito próxima do asfalto. Isso ilumina o aro/capa próximos sem voltar ao ponto luminoso debaixo da moto. A raspagem não possui luz própria.

Os materiais vêm dos templates URP já incluídos em Resources. Texturas e malha são criadas uma vez e compartilhadas; não há assets de imagem gerados externamente. A chama é renderizada por ParticleSystemRenderer, permanecendo fora da seleção de malhas do desgaste da rabeta.

## Som e acionamento

O pedido final preserva o **som anterior do Athlon**. `EngineAudio.cs` permanece sem alterações. Os eventos do Athlon continuam entrando em `EngineAudio.QueuePop`, usando a síntese original, o cálculo anterior de força com os mods e as faixas anteriores de cadência: 60–120 ms no corte e intervalo dependente do giro na desaceleração, encerrando abaixo de 30% do redline. O módulo continua usando o 2-step existente nas motos manuais, parado com a embreagem puxada/ponto morto; a PCX continua sem 2-step manual.

O props and bangs usa um estalo mais curto, em AudioSource 3D na boca, com ataque/final suaves e amplitude limitada. O controlador arma o alívio após carga sustentada, reconhece o fechamento gradual da borboleta e dispara 3–4 estalos decrescentes; reabrir a mão ou baixar o giro encerra a sequência. O teste anterior de queda instantânea de mais de 0,5 para menos de 0,15 não era alcançado normalmente pelo filtro do acelerador.

`EstalosEscape` separa esses regimes e limpa os estados ao desligar o motor, cair, guardar, instalar mods ou resetar. O tipo do último estalo segue numa extensão opcional de um byte no fim do pacote online v3. Leitores novos aceitam as versões sem extensão e usam o mod instalado como fallback; hosts antigos podem descartar os campos opcionais ao retransmitir.

## Faíscas

A emissão anterior chegava a 500 partículas/s por chamada, durava até 0,5 s, usava cor HDR 5 e uma luz de 2,2 m. Agora os contatos são agrupados por quadro, com orçamento compartilhado de até 38 partículas/s, vida de 45–140 ms, grãos de 1,8–4 mm, menor velocidade lateral e ricochete curto. O início da emissão é projetado no contato real com a rua por raycast, inclusive em rampas.

O desgaste informa uma estimativa de metal a partir do material do vértice de apoio: couro/espuma, plástico, carbono e vidro produzem resíduo discreto; quadro/cromado/metal produzem faíscas. Isso é uma classificação dos materiais disponíveis, não análise física da composição. A intensidade do som de raspagem também foi reduzida.

## Reproduzir a conferência

Use cópias isoladas com Unity 6000.6.12f1. Execute `KxMotos.KxTesteEfeitos.Batch` em batch/nographics, além dos testes existentes de grau, molejo e rua. Copie `Tools/AnalisePG2/KxConferenciaEfeitosLocal.cs` para Assets somente na cópia de teste e execute seu `Batch` com `-batchmode -force-d3d11`, sem `-quit` e sem `-nographics`.

O ensaio monta os seis modelos, controla pose e giro, integra o motor no trecho do Athlon e captura chama, pedaleira e rabeta. Usa produto/preferências separados. A prévia de áudio é renderizada offline com a mesma síntese e os mesmos eventos da conferência; não é gravação de uma partida manual nem captura do dispositivo de áudio. Os relatórios/capturas ficam em `Logs/efeitos_visual`.
