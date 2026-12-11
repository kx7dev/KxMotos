# Honda CB500X: referência para síntese física do som de motor

Pesquisa feita em 10/12/2026. Nenhum áudio ou vídeo foi baixado nem ouvido.

**Como ler a coluna de status**

- **Confirmado**: valor lido na página ou no manual citado.
- **Trecho**: valor visto só no resumo do buscador; a página original recusou a leitura automática. Confiança menor.
- **Estimativa**: conta ou inferência deste documento, com a conta mostrada.
- **Não encontrado**: nenhuma fonte localizada.

Os códigos [Fn] apontam para a seção Fontes.

## 1. Identificação da versão

Versão sugerida para o jogo: **2019 em diante** (mercado brasileiro com saída dupla, roda dianteira de 19"). Os números 2022/2023 são os mais bem documentados.

| Item | 2013-2018 | 2019-2021 | 2022+ (até virar NX500 em 2024) | Fonte |
|---|---|---|---|---|
| Código de fábrica (Europa) | PC46 (2013-2015), PC59 (2016-2018) | PC64 | PC64 | [F11] |
| Potência (35 kW) | 8.500 rpm | 8.600 rpm na tabela; 8.500 no texto | 8.600 rpm | [F2][F3][F4] |
| Torque (43 Nm) | 7.000 rpm | 6.500 rpm na tabela; 7.000 no texto | 6.500 rpm | [F2][F3][F4] |
| Admissão e comando | base | fechamento da admissão adiantado 5°, levante +0,3 mm (7,8 mm), duto de ar mais livre, cerca de 4% a mais de 3.000 a 7.000 rpm | como 2019 | [F3] |
| Injeção | PGM-FI | PGM-FI | PGM-FI com novo mapa, para melhorar a "sensação de torque" | [F4][F14] |
| Embreagem | multidisco úmida | assistida e deslizante | assistida e deslizante | [F2][F3][F4] |
| Ponteira | saída única (estimativa, ver seção 5) | **saída dupla**, nota "mais esportiva" | **saída dupla** | [F3][F4] |
| Silencioso | novo na linha 2017 europeia da X | redesenhado | igual em conceito | [F5][F3] |
| Norma | Euro 4 em 2017 | Euro 5 no modelo 2021 | Euro 5 | [F5][F6] |
| Ruído parado / em passagem | 91 dB(A) / não encontrado (só 2013-2014) | 89 / 72 dB(A) | 91 / 74 dB(A) | [F11] |

**O que muda no som:** o bloco, a cilindrada, o virabrequim e a compressão são os mesmos em todas as gerações. A diferença audível vem do silencioso/ponteira e, em segundo plano, do comando e do mapa de injeção.

**Brasil:** a linha 2018 declarava 50,4 cv a 8.500 rpm e 4,55 kgf.m a 7.000 rpm [F15]. A linha 2023 declarava 50,2 cv a 8.500 rpm e 4,54 kgf.m a 7.000 rpm [F14]. Um teste da geração com 19" usou 48 cv a 8.600 rpm e 4,5 kgf.m a 6.500 rpm [F16]. São números declarados por norma ou mercado diferentes, para um motor essencialmente igual.

## 2. Ficha mecânica

| Parâmetro | Valor | Fonte | Status |
|---|---|---|---|
| Arquitetura | 2 cilindros paralelos, refrigeração líquida, inclinação de 20° | [F7][F3] | Confirmado |
| Cilindrada | 471 cm³ (235,5 cm³ por cilindro) | [F1] | Confirmado |
| Diâmetro x curso | 67,0 x 66,8 mm | [F1] | Confirmado |
| Taxa de compressão | 10,7:1 | [F1] | Confirmado |
| Volume da câmara | 24,3 cm³ por cilindro | 235,5 / (10,7 - 1) | Estimativa |
| Comando e válvulas | DOHC, 4 válvulas por cilindro, balancins roletados | [F2][F4] | Confirmado |
| Diâmetro das válvulas | admissão 26,0 mm; escape 21,5 mm | [F2][F4] | Confirmado |
| Levante da admissão, 2019+ | 7,8 mm | [F3] | Confirmado |
| Duração e cruzamento do comando | não encontrado | - | - |
| Virabrequim | **180°**: moentes defasados em 180°, com eixo balanceador atrás dos cilindros | [F2][F3][F4][F5] | Confirmado |
| Intervalo de ignição | **180° - 540°** a cada 720° | regra geral do bicilíndrico a 180° [F17]; a publicação não é da Honda | Trecho + dedução do virabrequim |
| Cilindro que dispara primeiro | não encontrado (não altera o espectro da soma ideal) | - | - |
| Injeção | PGM-FI | [F1][F8] | Confirmado |
| Corpos de borboleta | 34 mm (2013, 2018 e 2019) | [F8][F9][F7] | Confirmado |
| Corpos de borboleta, 2022+ | não encontrado em número | - | - |
| Ignição | transistorizada digital, avanço eletrônico; vela NGK CPR8EA-9 | [F8][F1] | Confirmado |
| Potência no virabrequim | 35 kW a 8.600 rpm (8.500 até 2018) | [F4][F2] | Confirmado |
| Torque no virabrequim | 43 Nm a 6.500 rpm (7.000 até 2018) | [F4][F2] | Confirmado |
| Pressão média efetiva no pico | 11,5 bar | 4π x 43 / 471e-6 | Estimativa |
| Dinamômetro 2022 | 42,62 hp a 8.430 rpm; 29,26 lb-ft (39,7 Nm) a 6.520 rpm, Dynojet 250i | [F10] | Confirmado |
| Dinamômetro 2013 | 45 hp a 8.600 rpm; 29,5 lb-ft (40,0 Nm) a 7.000 rpm, "na roda" | [F12] | Confirmado |
| Marcha lenta | **1.200 ± 100 rpm** | [F1]; mesmo valor no manual 2015 dos EUA (trecho) [F18] | Confirmado |
| Redução primária | 2,029 | [F1][F15] | Confirmado |
| Dentes da primária | 69/34 ou 71/35 (ambos dão 2,029) | 69/34 = 2,0294; 71/35 = 2,0286 | Estimativa, contagem real não encontrada |
| Marchas 1ª a 6ª | 3,285 / 2,105 / 1,600 / 1,300 / 1,150 / 1,043 | [F1][F15] | Confirmado |
| Transmissão final | 15 x 41 dentes (2,733), corrente 520 de 112 elos | [F1][F7][F9] | Confirmado (2018, 2019, 2022) |
| Embreagem deslizante | não anunciada até 2018; **sim** de 2019 em diante | [F2][F3][F4] | Confirmado |
| Quickshifter | **não tem** | teste Bennetts 2022 [F13] | Confirmado |
| Autoblip | não tem (nenhuma fonte o menciona; não há nem quickshifter) | [F13] | Estimativa |
| Luz de troca (2019+) | padrão 8.750 rpm, ajustável de 5.000 a 8.750 | [F1][F3] | Confirmado; **não é o limitador** |
| Ventoinha | existe; liga parado ou em baixa velocidade | [F1]; fórum da CB500F [F19] | Confirmado / trecho |
| Temperatura, rpm e nº de pás da ventoinha | não encontrado | - | - |

### Curva de torque para o sintetizador

Pontos do dinamômetro Cycle World 2022 [F10]. A curva é descrita como plana, com pouca margem de giro depois do pico.

| rpm | Torque medido | Origem |
|---|---|---|
| 2.500 | acima de 33,9 Nm (25 lb-ft) | texto do teste |
| 6.520 | 39,7 Nm (29,26 lb-ft) | pico medido |
| 8.430 | 36,0 Nm | estimativa: 42,62 hp x 5252 / 8430 = 26,55 lb-ft |

O teste de 2013 também relata cerca de 25 lb-ft já a 2.500 rpm [F12]. Os pontos intermediários e os acima de 8.430 rpm não foram encontrados em número.

## 3. Acústica esperada

Todos os valores desta seção são **estimativas**, calculados a partir de 1.200 rpm, do virabrequim a 180° e dos picos da ficha.

Contas usadas:

- frequência de ciclo (ordem 0,5) = rpm / 120
- taxa média de ignição (ordem 1) = rpm / 60
- intervalo curto (180°) = 30.000 / rpm, em ms; intervalo longo (540°) = 90.000 / rpm, em ms

| Regime | rpm | Ordem 0,5 (Hz) | Ordem 1, média (Hz) | Ordem 1,5 (Hz) | Ordem 2 (Hz) | Ordem 2,5 (Hz) | Ordem 4 (Hz) | Intervalos (ms) |
|---|---|---|---|---|---|---|---|---|
| Marcha lenta | 1.200 | 10,0 | 20,0 | 30,0 | 40,0 | 50,0 | 80,0 | 25,00 / 75,00 |
| Médio | 4.000 | 33,3 | 66,7 | 100,0 | 133,3 | 166,7 | 266,7 | 7,50 / 22,50 |
| Pico de torque, 2019+ | 6.500 | 54,2 | 108,3 | 162,5 | 216,7 | 270,8 | 433,3 | 4,62 / 13,85 |
| Pico de torque, até 2018 | 7.000 | 58,3 | 116,7 | 175,0 | 233,3 | 291,7 | 466,7 | 4,29 / 12,86 |
| Pico de potência, até 2018 | 8.500 | 70,8 | 141,7 | 212,5 | 283,3 | 354,2 | 566,7 | 3,53 / 10,59 |
| Pico de potência, 2019+ | 8.600 | 71,7 | 143,3 | 215,0 | 286,7 | 358,3 | 573,3 | 3,49 / 10,47 |
| Limitador (estimado) | 9.000 | 75,0 | 150,0 | 225,0 | 300,0 | 375,0 | 600,0 | 3,33 / 10,00 |

### Ordens dominantes

Somando dois pulsos idênticos em 0° e 180° de um ciclo de 720°, o ganho da ordem n é |1 + e^(-jπn)|:

| Ordem | 0,5 | 1 | 1,5 | 2 | 2,5 | 3 | 3,5 | 4 |
|---|---|---|---|---|---|---|---|---|
| Ganho (1 cilindro = 1) | 1,414 | **0** | 1,414 | **2** | 1,414 | **0** | 1,414 | **2** |

O que isso implica:

- **As meias ordens (0,5; 1,5; 2,5; 3,5) são a assinatura do motor.** Elas vêm do espaçamento desigual e dão o ritmo "dois pulsos e pausa".
- **As ordens 2 e 4 são as mais reforçadas.** A ordem 2 equivale a 1/(intervalo de 180°).
- **As ordens 1 e 3 se cancelam na soma ideal.** A taxa média de ignição, que seria o tom óbvio, quase some depois do coletor.
- No motor real o cancelamento não é total. Primários de comprimento ou fluxo diferente, pulsos desiguais e variação de ciclo devolvem um pouco de ordem 1 e 3.
- O ganho acima é só do espaçamento. O espectro final depende também da forma do pulso e das ressonâncias do escape.

Teste de validação: no espectro do som sintetizado após o coletor, em regime constante, as ordens 1 e 3 devem ficar bem abaixo das ordens 0,5, 1,5 e 2. Se a ordem 1 dominar, o motor está sendo sintetizado como bicilíndrico a 360°.

### Ruídos mecânicos

- **Engrenagens:** a primária e o balanceador usam engrenagens bipartidas ("scissor gears") para reduzir ruído [F3][F4]. O assobio de engrenagem deve ficar baixo.
- **Frequência da primária:** com a hipótese de 34 dentes no pinhão, 34 x 6.500 / 60 = 3.683 Hz a 6.500 rpm. Estimativa; depende da contagem real de dentes.
- **Corrente de comando:** descrita pela Honda como silenciosa [F4]. Donos da CBR500R relatam tique-taque no cabeçote e ruído de corrente que some com o motor quente (trecho) [F20].
- **Embreagem:** mudança de ruído perto da embreagem é citada como normal no mesmo fórum (trecho) [F20].
- **Vibração:** perceptível só perto dos 8.750 rpm, em guidão e pedaleiras [F21]. Um dono cita vibração entre 4.500 e 5.500 rpm [F13].

## 4. Limitador

**Não foi encontrado valor oficial de corte.** As fontes disponíveis divergem:

| Indicação | Valor | Fonte | Status |
|---|---|---|---|
| Luz de troca, valor máximo | 8.750 rpm | manual 2022 [F1] | Confirmado, mas é aviso |
| Faixa vermelha segundo a imprensa | 8.500 (Rider e MCNews, trechos) e 8.750 rpm (Autocar India, lido) | [F22][F23][F21] | Divergente |
| CBR500R, mesmo motor: gira até "pouco mais de 9.000 rpm" | > 9.000 rpm | [F24] | Confirmado na página |
| Donos da CB500X: limitador a 9.000 rpm; giro máximo em dinamômetro de cerca de 9.000 | 9.000 rpm | ADVRider [F25] | Trecho |
| Dono da CB500X: corte perto de 8.500 rpm | 8.500 rpm | cb500x.com [F26] | Trecho |
| Velocidade máxima em 6ª, modelo 2018 | 9.100 rpm | Autoentusiastas [F15] | Confirmado na página |

- **Valor sugerido: 9.000 rpm** (estimativa). Duas fontes indicam cerca de 9.000 e outra indica pouco acima disso. O dado de 9.100 rpm e o relato de 8.500 rpm mostram a incerteza; leitura de painel pode explicar parte dela.
- **Tipo de corte: não encontrado.** Corte de combustível é a hipótese mais provável, por ser o mais comum em veículos de rua [F27], mas essa referência fala de carros.
- **Histerese e cadência do corte: não encontrado.** Qualquer valor no sintetizador será escolha de projeto, a ajustar de ouvido.

## 5. Escape

| Item | Valor | Fonte | Status |
|---|---|---|---|
| Layout | 2 em 1, com sonda de oxigênio e catalisador | release 2015 [F2] | Confirmado |
| Ar secundário (PAIR) | integrado ao cabeçote | [F2] | Confirmado |
| Silencioso 2013-2015 | peso de 4,2 kg (catálogo Akrapovic para CB500F/X e CBR500R, ano não especificado no trecho) | [F28] | Trecho |
| Silencioso 2016, CB500F | 2 câmaras internas ligadas por tubo perfurado, mais curto e 2 kg mais leve, "nota nítida" ao subir o giro | [F29] | Confirmado **para a CB500F** |
| Silencioso da X, linha 2017 | "novo silencioso"; estrutura interna não descrita | [F5] | Confirmado |
| O da X usa as mesmas 2 câmaras? | provável, pela plataforma comum | - | Estimativa |
| Silencioso 2019+ | um silencioso com **duas saídas** | [F3][F4] | Confirmado |
| Saídas até 2018 | **uma** | a Honda apresenta a saída dupla como novidade de 2019 [F3] | Estimativa |
| Tubo primário original | interno 29,2 mm, externo 32 mm | fórum CBR500R [F30] | Trecho, ano não informado |
| Tubo após o coletor, original | interno 40 mm, externo 42,8 mm | fórum CBR500R [F30] | Trecho, ano não informado |
| Encaixe de ponteiras esportivas | 51 mm | anúncios de peças [F31] | Trecho; é peça paralela, não a medida original |
| Comprimento dos primários, do intermediário e do silencioso | não encontrado | - | - |
| Volume do silencioso e diâmetro das saídas | não encontrado | - | - |
| Posição exata do catalisador | não encontrado | - | - |

Como preencher os comprimentos que faltam: medir numa moto real. A ressonância de um quarto de onda é f = c / (4L). Com gás a cerca de 800 K (hipótese), c = √(1,35 x 287 x 800) = 557 m/s.

### Nível de ruído

| Versão | Em passagem | Parado | Fonte |
|---|---|---|---|
| 2013-2014 | não encontrado | 91 dB(A) | [F11] |
| 2015-2018 | não encontrado | não encontrado | - |
| 2019-2021 | 72 dB(A) | 89 dB(A) | [F11] |
| 2022-2023 | 74 dB(A) | 91 dB(A) | [F11] |
| 2022, dado da Honda | L-urban 74 dB; L-wot 76,7 dB | - | [F4] |

- **Rotação do ensaio parado: não encontrada para a moto original.** Estimativa: metade da rotação de potência máxima, ou seja, 8.600 / 2 = 4.300 rpm. A LeoVince mede a ponteira dela exatamente a 4.300 rpm [F32].
- **Ponteira esportiva, 2019-2023 (LeoVince LV One Evo):** 84,8 dB(A) com db-killer e 91,4 dB(A) sem, a 4.300 rpm [F32]. O db-killer vale 6,6 dB. Não comparar direto com os 89-91 dB(A) originais: o método pode ser outro.

### Descrições do ronco

- Honda, 2019+: "rasping high-rpm howl", um uivo áspero em alta rotação [F4].
- Autoentusiastas, 2018: ronca grosso em baixa e o grito empolga em giro alto; em cruzeiro não incomoda [F15].
- Motonline, geração 2019+: ronco grave e baixo, que o autor aprovou; na estrada o vento encobre [F16].
- Motoo: mais grave em baixa, mais estridente em alta (trecho) [F33].
- Bennetts, 2022: silenciosa em marcha lenta e contida em alta. Donos acham abafada demais [F13].
- Autocar India: mais grave que o bicilíndrico 650 da Kawasaki, com estalos e borbulhos ocasionais [F21].

Alvo perceptivo: grave, seco e contido em baixa; áspero, com mais médios, acima do pico de torque. Na câmera a bordo, o vento domina em velocidade de estrada.

## 6. Desaceleração

- **Corte de combustível:** com acelerador fechado, a central corta os injetores. Um dono da CB500X indica atuação **entre 4.000 e 9.100 rpm** (trecho) [F34]. A Honda não publica esses limites.
- **Escape original:** há estalos e borbulhos ocasionais e discretos [F21][F13]. Num fórum da CBR500R, um dono diz ouvi-los de leve mesmo na ponteira original, e outro diz que a ponteira fechada os esconde (trecho) [F35].
- **Escape esportivo:** os estalos ficam claros. Os donos os atribuem ao ar secundário (PAIR), que queima o resto de combustível no escape quente; bloquear o PAIR é o remédio usual (trecho) [F35].
- **Embreagem deslizante (2019+):** suaviza reduções fortes [F3], portanto a subida de giro na redução é menos brusca que em 2013-2018 (estimativa).

Modelo sugerido (estimativa, a ajustar de ouvido):

1. Acelerador fechado acima de 4.000 rpm: sem combustão; manter só o bombeamento de ar e o ruído mecânico.
2. Estalos concentrados na entrada do corte e na retomada da injeção, perto de 4.000 rpm, onde há combustível residual.
3. Original: estalos raros e de baixa amplitude. Esportivo: mais frequentes e mais fortes.

## 7. Referências de escuta

URLs vistas em resultados de busca. Título e canal foram conferidos nos metadados públicos do YouTube. **O conteúdo não foi ouvido**; a descrição vem do título e do resumo do buscador.

| # | URL | Título | Canal | O que mostra | Escape |
|---|---|---|---|---|---|
| 1 | https://www.youtube.com/watch?v=htmywBA7Se8 | Honda CB 500 X 2021 Pure sound stock exhaust | Ygraen Orlok | som puro do escape, moto parada ou não: não informado | Original, saída dupla |
| 2 | https://www.youtube.com/watch?v=24YH-_rR-y8 | 2022 Honda CB500X - Factory Exhaust Sound Check - Episode 5. | Ride with Warro | teste de som; o autor cita estalos ao ganhar velocidade | Original, saída dupla |
| 3 | https://www.youtube.com/watch?v=aEuh7qn32JY | Honda CB500X 2022 Acceleration, Overtaking, POV riding (raw engine sound) | Ma Rian The Rider | a bordo, 0-100 km/h e ultrapassagens; anunciado sem música e sem fala | Não informado |
| 4 | https://www.youtube.com/watch?v=h_mY44o3P6s | Honda CB500X RAW POV Drive on Mallorca Island (2015 Model) by Damn Fast | Damn Fast | a bordo em serra, geração 2013-2018 | Não informado |
| 5 | https://www.youtube.com/watch?v=ADCfGOQVmIU | Som do novo escapamento de dois furos e ronco do motor da CB500X 2020 - Europa | Marcello Garcia | ronco da ponteira de duas saídas, em português | Original (pelo título) |
| 6 | https://www.youtube.com/watch?v=wSZBPFr7iJs | DYNO CBR500R All Stock www.tyga-performance.com | Paul Pearmain | puxada em dinamômetro, 43,5 hp; mesma família de motor, outra moto | Original |

Não foi encontrado vídeo específico de partida a frio, de limitador ou de passagem externa com escape original.

## 8. Lacunas

- Rotação exata, tipo (combustível ou ignição), histerese e cadência do limitador.
- Comprimentos dos tubos, volume do silencioso, diâmetro das saídas e posição do catalisador. Os diâmetros existentes vêm de um fórum.
- Estrutura interna do silencioso da CB500X, tanto 2017 quanto 2019+.
- Duração, cruzamento e levante de escape do comando; avanço de ignição.
- Ordem de disparo dos cilindros e contagem real de dentes da primária.
- Curva de torque completa; só há três pontos.
- Ruído homologado de 2015 a 2018, rotação do ensaio e valores da homologação brasileira.
- Ventoinha: temperatura de acionamento, rotação e número de pás.
- Comprovação oficial do corte de combustível na desaceleração e da rotação de retomada.
- Manual de serviço: não lido. O ManualsLib, a Honda EUA e a Honda Brasil recusaram a leitura automática. Abrir o manual de serviço e o manual brasileiro de 2015 num navegador deve resolver parte das lacunas.
- A pesquisa foi encerrada quando o limite de buscas da sessão acabou; buscas extras sobre o limitador e o corte na desaceleração não chegaram a rodar.

## 9. Fontes

**Oficiais (Honda)**

- [F1] Manual do proprietário CB500X 2022, pp. 36-37, 46, 123-124: https://honda-moto.ro/wp-content/uploads/22-CB500X_42MKPA200_eng_OM_Print.pdf
- [F2] Release 2015 CB500X: https://hondanews.eu/eu/en/motorcycles/media/pressreleases/35607/2015-cb500x
- [F3] Release 2019 CB500X: https://hondanews.eu/eu/cs/motorcycles/media/pressreleases/155720/2019-honda-cb500x
- [F4] Release 2022 CB500X: https://hondanews.eu/eu/fi/motorcycles/media/pressreleases/341954/22ym-honda-cb500x
- [F5] Release 2017 CB500X: https://hondanews.eu/eu/en/motorcycles/media/pressreleases/83092/2017-honda-cb500x
- [F6] Release 2021 CB500X: https://hondanews.eu/gb/en/motorcycles/media/pressreleases/306387/21ym-honda-cb500x
- [F7] Especificações 2019, EUA: https://hondanews.com/en-US/powersports/releases/release-2afa0bfc552f44539dcc2d547d2774f7-2019-honda-cb500x-specifications
- [F8] Especificações 2013, EUA: https://hondanews.com/en-US/powersports/releases/release-e08e8ff0e84840e0a4af918ba4101c86-2013-honda-cb500x-cb500x-abs-specifications
- [F9] Especificações 2018, EUA: https://hondanews.com/en-US/powersports/releases/release-2e695a0fadee4d079658af2cbf1487c4-2018-honda-cb500x-specifications
- [F18] Manual do proprietário 2015, EUA (trecho): https://cdn.powersports.honda.com/documentum/MWOM/ml.remawmom.2015_31mjvc10_cb500x.pdf
- [F29] Release 2016 CB500F: https://hondanews.eu/eu/en/motorcycles/media/pressreleases/66606/2016-honda-cb500f

**Testes, dinamômetros e bancos de dados**

- [F10] Cycle World, dinamômetro 2022: https://cycleworld.com/story/bikes/honda-cb500x-dyno-test-2022
- [F11] Motorrad & Reisen, dados por ano: https://www.motorradundreisen.de/motorraddatenbank/honda/cb500x-10961.html
- [F12] Motorcycle.com, teste 2013: https://www.motorcycle.com/manufacturer/honda/2013-honda-cb500x-review.html
- [F13] Bennetts, teste 2022: https://bennetts.co.uk/bikesocial/reviews/bikes/honda/cb500x-2022-review
- [F14] Mecânica Online, linha 2023 Brasil: https://mecanicaonline.com.br/2022/04/honda-cb-500f-e-cb-500x-2023-trazem-importantes-novidades-tecnicas-para-evoluir-em-performance-e-seguranca/
- [F15] Autoentusiastas, teste 2018: https://autoentusiastas.com.br/2018/02/honda-cb-500x-rapida-agradavel-e-sensata/
- [F16] Motonline, teste: https://motonline.com.br/noticia/cb-500x-consumo-e-desempenho-teste/
- [F17] Wikipedia, motor bicilíndrico em linha (trecho): https://www.wikipedia.org/wiki/Parallel_twin
- [F21] Autocar India: https://www.autocarindia.com/bike-reviews/honda-cb500x-review-test-ride-420340
- [F22] Rider Magazine (trecho): https://ridermagazine.com/2014/01/02/2013-honda-cb500x-road-test/
- [F23] MCNews (trecho): https://www.mcnews.com.au/honda-cb500x-review-motorcycle-test/
- [F24] Motostatz, CBR500R: https://motostatz.com/honda-cbr500r-acceleration/
- [F27] Wikipedia, limitador de giro (trecho): https://en.wikipedia.org/wiki/Rev_limiter
- [F33] Motoo (trecho): https://www.motoo.com.br/teste-honda-cb-500x/

**Peças e fóruns**

- [F19] Bike Chat Forums, ventoinha da CB500F (trecho): https://www.bikechatforums.com/viewtopic.php?p=4348203
- [F20] CBR500 Riders, ruído de motor (trecho): https://cbr500riders.com/forum/cbr500-general-discussion-forum/15746-engine-noise-yours-tappy.html
- [F25] ADVRider (trecho): https://www.advrider.com/f/threads/honda-cb500x.840842/page-378
- [F26] cb500x.com, limitador (trecho): https://www.cb500x.com/index.php?topic=10184.0
- [F28] RevZilla, Akrapovic (trecho): https://www.revzilla.com/motorcycle/akrapovic-slip-on-exhaust-honda-cb500f-cb500x-cbr500r
- [F30] CBR500 Riders, medidas do escape (trecho): https://www.cbr500riders.com/threads/withmonica-full-exhaust.69881/
- [F31] Anúncio de tubo intermediário de 51 mm (trecho): https://www.ebay.com/itm/404087814039
- [F32] LeoVince LV One Evo, 2019-2023: https://www.leovince.com/en-cn/product/14314eu-lv-one-evo-honda-cb-500-x-2019-2023
- [F34] cb500x.com, corte na desaceleração (trecho): https://www.cb500x.com/index.php?topic=12253.0
- [F35] CBR500 Riders, estalos na desaceleração (trecho): https://www.cbr500riders.com/threads/exhaust-popping-on-decel.18289/
