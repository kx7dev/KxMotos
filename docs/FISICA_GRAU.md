# Física e mobilidade — perfil Projeto Grau 2

## Referência e evidência

Referência fornecida: `C:\Users\kx\Desktop\ProjetoGrau2_APK\extraido\ExportedProject`, com o binário ARM64 e metadados em `ProjetoGrau2_IL2CPP`.

SHA-256 de `libil2cpp.so`: `9e6d77ac3ae48f1f3773e6fc6799830d86467c069dbe39b84a546c5492bf13b4`.

O controlador identificado é `ArcadeBP_Pro.ArcadeBikeControllerPro`. A análise usou Il2CppDumper, Capstone, Ghidra 12.2 e execução de helpers ARM64 em Unicorn. O projeto exportado contém scripts sem implementação e MonoBehaviours sem os campos originais; as fórmulas e os valores abaixo foram recuperados do binário e dos metadados, e não inferidos das malhas.

| Parte | RVA no binário |
| --- | --- |
| Construção das curvas e tangentes | `0x2E07CD0` |
| Parâmetros gerais de mobilidade | `0x2E07EB0` |
| Parâmetros do grau | `0x2E0802C` |
| Esterço por velocidade | `0x2DE8254` |
| Estado suavizado da curva | `0x2DE09F8` |
| Direção e pivô traseiro | `0x2DE1EA0` |
| Integração do grau | `0x2DE4F5C` |
| Velocidade para subir sem ultrapassar a altura pedida | `0x2DE8944` |
| Mola da inclinação no grau | `0x2DE8C1C` |

O importador ELF do Ghidra usa base `0x100000`; o script soma essa base aos RVAs. Os corpos são limitados pelo método seguinte do dump e os helpers de exceção são marcados como não retornando. As primeiras tentativas de decompilação sem esses ajustes foram descartadas.

## Comportamento implementado

`MobilidadePG2` contém as tabelas originais, com tangentes calculadas pela secante entre as chaves vizinhas:

| km/h | Giro com comando cheio, graus/s | Inclinação, graus |
| --- | --- | --- |
| 0 | 110 | 0 |
| 10 | 110 | 10 |
| 20 | 115 | 18 |
| 30 | 115 | 25 |
| 40 | 112 | 31 |
| 60 | 105 | 38 |
| 90 | 92 | 44 |
| 150 | 65 | 45 |

O giro é convertido em esterço pela distância entre eixos, com teto suave de 45 graus e sensibilidade de referência 32,4. O comando passa por rampa e filtros; a proa acompanha a inclinação na troca de lado. No grau há pivô de baixa velocidade, limitação lateral, três filtros na guinada, mola de roll e contraesterço visual. A compensação lateral usa o apoio traseiro para impedir a traseira de varrer o chão ao girar pelo centro da moto.

`GrauPG2` usa equilíbrio de 62 graus no plano, corrigido pela inclinação da rua; puxada de 600 graus/s², gravidade de 272 graus/s², freio de 400 graus/s² e amortecimento de 2,2 com ajuda adicional de 3 perto do ponto. A puxada alivia nos 20 graus anteriores ao equilíbrio. Acima de 8 graus, o acelerador assume o controle, com fator 0,35 e rampa de 0,15 s. A aceleração que levanta tem resposta 0,35, enquanto a desaceleração que baixa mantém resposta 1. Sem apoio, o giro é conservado.

O tranco de embreagem usa a inércia do motor e pode pedir um pulinho limitado. Puxar o manete não injeta torque extra. Reset limpa forças, comandos, rampa da rua, embreagem, suspensão e os estados da mobilidade.

A rabeta limita a velocidade angular no contato, em vez de rebater e causar queda instantânea. Nos modelos deste projeto, insistir acelerando apoiado na rabeta por 2,5 s, sem frear ou jogar o corpo para frente, causa queda. O freio permite recuperar antes disso.

## Ajuste das motos fortes

A fórmula de escala por massa da referência (`sqrt(200 / massa)`) usa a massa da ficha da moto neste projeto. A XJ6F usa escala de puxada 0,85 e a S1000RR usa 0,65; as outras usam 1. Esses dois valores são calibrações solicitadas para reduzir a subida brusca, usando o papel do `externalLiftScale` original.

No ensaio do controlador real da S1000RR, com partida a 36 km/h, acelerador e corpo para trás: 30 graus em 0,74 s, 60 graus em 1,07 s e pico de subida de 100,2 graus/s. O freio traseiro recuperou a moto. Esses são resultados do rig sintético, não medições de uma moto real.

## Validação e reprodução

No Unity, fora do Play: **KxMotos → Teste do grau**. O relatório é `Logs/teste_grau.txt`. Também pode executar com o projeto fechado no editor:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath (Get-Location).Path `
  -executeMethod KxMotos.KxTesteGrau.Batch -quit -logFile Logs/grau_unity.log
```

O batch retorna 0 quando os testes passam e 1 em caso de falha. Os testes de integração chamam o `MotoController` real. O rig usa piso plano e geometria sintética padrão, sem carregar o mapa ou salvar cenas e PlayerPrefs.

Validação local de 06/12/2026: **62 testes passaram, zero falhas**; build Windows no Unity 6000.6.12f1 concluído com zero erros. Foram capturadas as duas mãos da S1000RR no jogo, com `Freio=1`, `Embreagem=1` e câmbio manual. Relatórios e capturas locais ficam em `Logs` (fora do Git).

`Tools/AnalisePG2/golden_arm64.json` registra resultados obtidos executando os helpers originais. Há comparação de esterço, autoridade de curva, rampa/filtros, mola lateral e 13 amostras de ângulo/velocidade do núcleo do grau. O ensaio angular ARM64 usa plano, 10 m/s constantes, 200 kg e ausência da curva de aceleração (sem fade por velocidade); as substituições de chamadas Unity estão declaradas no script.

Para reproduzir os números, com Python e `capstone`, `pyelftools`, `unicorn`:

```powershell
python Tools/AnalisePG2/golden_arm64.py 'CAMINHO/libil2cpp.so' Logs/golden_arm64.json
python Tools/AnalisePG2/extrair_abp.py 'CAMINHO/libil2cpp.so' 'CAMINHO/fisicas-e-etc.cs' Logs/abp_arm64.txt
python Tools/AnalisePG2/preparar_ghidra.py 'CAMINHO/libil2cpp.so' 'CAMINHO/script.json' Logs/pg2_simbolos
```

Para repetir a decompilação, importe esse ELF no Ghidra e execute `ExportarFisica.java` com os argumentos `alvos.tsv`, `simbolos.tsv` e o caminho do `.c` de saída. Os dois TSV são gerados pelo último comando. O script configura os tipos e limita os corpos antes de decompilar; o limite pelo próximo símbolo é uma fronteira de análise, não uma medição do tamanho real de cada função.

## Alcance da equivalência

As curvas e os núcleos matemáticos comparados têm origem confirmada e paridade numérica com o binário no contexto dos ensaios. A integração de direção adapta raycasts, Rigidbody, modelos, câmera e controles próprios do KxMotos. A normalização por massa, as escalas das motos fortes e a regra de sobrecarga da rabeta são adaptações explícitas. O perfil não constitui uma reprodução integral certificada do jogo original, incluindo eventuais valores serializados, ajustes de sensibilidade e outros componentes do APK.
