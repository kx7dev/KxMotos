# Oficina, remap e combustível

Esta página registra a primeira etapa. A revisão ampliada de montagem, áudio e multiplayer está em [REVISAO_OFICINA_2026-12-06.md](REVISAO_OFICINA_2026-12-06.md), com a matriz e os resultados mais recentes.

A implementação amplia as telas e os locais já existentes. Não substitui modelos, calibração das mãos, comandos nem os sons do Athlon.

## Usar no jogo

Perto do serviço, pressione **T** no PC ou toque no aviso. Pare a moto para usar a oficina/remap.

- **Mecânica e performance:** preparação, turbo, Athlon, pneus, remap e reparo de rabeta/banco.
- **Peças e pintura:** catálogo das malhas efetivamente presentes, filtro por categoria, prévia ao vivo que gira ao arrastar, cores RGB, acabamento fosco/acetinado/brilhante, restaurar uma peça ou todas. Escape pode ser retirado e reinstalado nas seis motos. Suporte de placa aparece quando há geometria separável no modelo. Retirar um componente não desliga seu osso, a roda ou o guidão.
- **Remap:** presets e ajuste fino; mapa 8 × 6 por RPM/carga para torque e avanço, mistura, resposta do acelerador, pressão limitada ao turbo instalado e giro do 2-step com Athlon. A edição é um rascunho independente. **Gravar na ECU** aplica após terminar; sair do serviço, mover ou trocar a moto cancela. O dinamômetro e o motor compartilham as funções de torque/pressão. São calibrações de simulação, não arquivos utilizáveis em uma ECU real.
- **Posto:** escolha 1 L, 5 L ou completar. A moto deve estar parada junto à bomba; iniciar desliga o motor. **Interromper** ou fechar conserva os litros já colocados. **Ligar motor** permite sair após abastecer. O serviço acompanha a economia atual e é gratuito.

## Combustível

Volume em litros separado por moto. Primeiro uso começa cheio; reset e garagem conservam o tanque. Tanque vazio corta combustão e puxada motorizada sem bloquear roda livre/freios. Consumo considera motor ligado, giro, carga, potência, mistura e turbo; marcha lenta consome, motor desligado e moto remota não drenam o tanque local. Grava a cada 15 s, ao trocar, perder foco, pausar/sair e interromper/terminar abastecimento.

Capacidades configuradas da simulação: XJ6F 17,3 L; CG 14 L; PCX 8 L; CB500X 17,7 L; Twister 14,1 L; S1000 RR 16,5 L. Vazão de abastecimento 0,7 L/s. Consumo usa referência de 0,31 kg/kWh e densidade 0,745 kg/L, com termo de marcha lenta; não é medição de consumo de fábrica.

As quatro bombas preservam X/Y/Z/R fornecidos:

| Bomba | X | Y | Z | Yaw |
|---|---:|---:|---:|---:|
| 1 | -113,9 | -2,5 | 446,8 | 117° |
| 2 | -118,3 | -2,5 | 443,5 | 108° |
| 3 | -113,2 | -2,5 | 458,6 | 301° |
| 4 | -117,6 | -2,5 | 455,2 | 294° |

No Bairro KX, a lista compartilhada de marcadores alimenta minimapa e mapa grande: **uma oficina e um posto**. Remap, baias de carro e bombas individuais não geram marcadores extras. No mundo, ícones Material Icons pequenos e nome do serviço próximo evitam os letreiros sobrepostos.

## Código e persistência

`MotoCombustivel.cs`: tanque, consumo, partida e abastecimento. `MotoPersonalizacao.cs`: catálogo e propriedades por renderer/material, sem alterar materiais compartilhados. `MotoPecasSeparadas.cs`: separação das ilhas do escape da CG antes da preparação do desgaste. `RemapMapa.cs` e `MotoMods.cs`: calibração, cópia profunda, limites, interpolação e migração do remap anterior. `HudPersonalizacao.cs`, `OficinaPreview.cs`, `HudRemapMapa.cs`, `HudPosto.cs`: interfaces. `LocaisMapa.cs`, `HudLocais.cs`, `HudMapa.cs`: serviços e marcadores.

PlayerPrefs: `kx_combustivel_<moto>`, `kx_personalizacao_<moto>`, `kx_montagem_<moto>`, `kx_remapmapa_<moto>`. Os remaps anteriores em `kx_remapaj_` são lidos quando ainda não há mapa completo. A revisão ampliada usa protocolo de movimento v5 e snapshot confiável de configuração: peças, cores/acabamentos individuais e mapas completos são salvos localmente e sincronizados na sala. Todos os participantes devem usar esta versão.

O desgaste conhece o renderer de cada ponto de apoio e ignora peças retiradas. O catálogo usa somente materiais originais e exclui o miolo temporário para continuar válido após reparar a rabeta. Escape retirado suspende seu efeito na boca antiga.

## Verificação

**KxMotos → Teste da oficina e combustível**, ou Unity batch `-executeMethod KxMotos.KxTesteOficinaPosto.Batch`. Relatório: `Logs/teste_oficina_posto.txt`.

`Tools/AnalisePG2/KxConferenciaOficinaLocal.cs` é um roteiro de conferência, protegido por `UNITY_EDITOR`. Deve ser copiado apenas para `Assets/KxMotos/Scripts` de uma cópia isolada e executado com `-batchmode -force-d3d11 -executeMethod KxConferenciaOficinaLocal.Batch`. Ele usa empresa/produto de validação separados, testa os seis modelos e gera capturas em `Logs/oficina_visual`. São cenários controlados, não pilotagem manual. Não copiar o helper para o projeto de produção.

Validação realizada em 06/12/2026 com Unity 6000.6.12f1:

- 136 verificações passaram: oficina/combustível 33, grau 62, molejo 10, desgaste 15 e efeitos 16.
- Conferência em Play Mode dos seis modelos: catálogo, retirada/reinstalação do escape, pintura individual e persistência, integração com desgaste, gravação/cancelamento do remap e abastecimento parcial. Nenhuma falha.
- Inicialização no Bairro KX, mapa grande e dois marcadores agrupados conferidos no mapa original. Nenhuma falha.
- Ajuste fino conferido sem kits, com turbo/Athlon e na PCX: seis verificações passaram. Pressão exige turbo; 2-step exige Athlon e não aparece como disponível na CVT.
- Windows x64 compilado com zero erros em `Builds/Windows-Oficina/KxMotos.exe`. Conservar a pasta inteira ao distribuir. O build usa os mesmos scripts de produção, conferidos por hash.

Capturas e relatórios: `Logs/oficina_final`. As pastas `Logs` e `Builds` são artefatos locais ignorados pelo Git. Não foi realizado teste manual de pilotagem nem build iOS nesta entrega.
