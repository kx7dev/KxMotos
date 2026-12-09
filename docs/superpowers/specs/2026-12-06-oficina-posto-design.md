# Oficina, remap e combustível

Pedido: personalizar as peças reais das seis motos, melhorar os serviços no mundo, ampliar o remap funcional e abastecer em quatro bombas do Bairro KX. Manter as alterações locais existentes. O pedido anterior de prompt de física foi suspenso pelo usuário.

## Implementação escolhida

Ampliar a oficina, o HUD e o controlador existentes em Unity/UGUI. Reutilizar as malhas das próprias motos: reinstalar o escape original, retirar o escape e o suporte de placa quando houver uma peça separável, pintar partes individualmente, escolher acabamento e restaurar. Criar catálogo com identificadores estáveis, sem modificar materiais compartilhados ou os pontos de mão/roda. Nenhuma peça é prometida quando estiver inseparável de uma malha estrutural.

Alternativas consideradas: substituir todo o sistema por outro pacote exigiria refazer controles e persistência; importar motos inteiras do dump substituiria os modelos atuais. A ampliação mantém a montagem e as medidas já ajustadas. Esta é uma decisão de implementação, não uma opção escolhida pelo usuário.

## Interface

Preservar a linguagem visual do HUD. Oficina com abas de mecânica e personalização; lista de peças, estado instalado/retirado, cores, acabamento e restauração. O remap mantém antes/depois, mas o mapa editável de giro/carga precisa alimentar a mesma função de torque usada pelo motor. Alterações pendentes não alteram a moto até concluir a gravação. Cancelamento, movimento ou troca de moto invalidam a gravação.

No mundo, marcadores pequenos com ícones de mecânica, preparação e combustível. Nomes próximos ao serviço, evitando os quatro letreiros grandes sobrepostos. No mapa, a oficina e suas baias compartilham uma marcação; as quatro bombas compartilham outra. Não desenhar remap nem bombas individuais no mapa.

## Combustível

Estado em litros separado por moto, persistente ao trocar, guardar, resetar e fechar. Vazão relacionada ao motor ligado, RPM/carga/potência e calibração, com consumo em marcha lenta e nenhuma drenagem remota ou com motor desligado. Zero litro desliga a combustão sem travar a roda. As capacidades e vazões são parâmetros da simulação, não telemetria medida de fábrica.

Bombas: (-113.9,-2.5,446.8), yaw117; (-118.3,-2.5,443.5), yaw108; (-113.2,-2.5,458.6), yaw301; (-117.6,-2.5,455.2), yaw294. Registrar os quatro pontos de interação; reutilizar a geometria do posto já presente no mapa. Abastecimento exige moto parada, próxima e motor desligado, termina ao atingir a quantidade/capacidade e permite cancelar conservando o volume já abastecido. Serviço gratuito acompanha a economia atual do jogo.

## Verificação

Compilar em cópia isolada. Exercitar consumo, tanque vazio, desligado, limites, persistência, reset sem reabastecimento, quatro coordenadas e dois marcadores agrupados, edição e cancelamento do remap, efeito numérico do mapa no torque. Conferir a identificação e visibilidade de escape/placa nos seis modelos e renderizar oficina, remap e posto em paisagem desktop e celular. Nunca reverter QualitySettings nem Tools/ImportarMapaPG2.
