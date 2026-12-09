# Oficina modular e multiplayer

## Pedido e direção

### Ampliação confirmada durante a execução

O usuário ampliou o pedido para revisão completa, identidade sonora por motor/escape, referências brasileiras, matriz de todas as combinações realmente testadas, gameplay, persistência/reconexão, otimização e relatório detalhado. Depois dispensou explicitamente os testes em iPhone por enquanto: fará essa etapa posteriormente. Não registrar testes iOS como executados.

Decisões de engenharia para essa ampliação: preparar malhas separadas e prefabs/transformações em assets individuais de cada moto, evitando classificação e adaptação genérica em runtime; gerar 11 estilos de escape autorais no Blender com três LODs; manter cilindros/cilindrada e cadência por motor ao mudar o escape; testar DSP e produzir evidência PCM além de validar estados da rede. Valores sonoros são parâmetros de síntese do jogo, não medições de fábrica.

Restrição confirmada em `Assets/KxMotos/CREDITOS.txt`: XJ6F e S1000 RR são listadas como CC BY-NC-SA. Essa revisão técnica não converte a licença dos modelos em permissão comercial. Recursos extraídos do PG2 têm origem documentada, mas o dump não fornece comprovação de licença comercial. Novos escapes usam geometria autoral sem logotipos e sem áudios copiados; registrar claramente essa distinção no relatório.

Ampliar a oficina existente para trocar peças por modelos de verdade, remover bolha, frente, rabeta, placa e outros componentes, e sincronizar toda a preparação/pintura/peças no multiplayer. A entrega anterior só retirava o escape original e não atendia a essa expectativa. O usuário já autorizou execução autônoma; não há nova etapa de aprovação.

Preservar a identidade existente (Rajdhani, superfícies escuras, laranja da mecânica e ícones Material Icons). A tela de montagem terá uma moto grande como centro, categorias legíveis, opções com nome, estado instalado/prévia e ação explícita de instalar/restaurar. A pintura detalhada continua acessível em aba própria. A prévia não grava nem publica alterações até instalar; cancelar/fechar descarta a peça em prévia.

## Escolhas de implementação

- Reaproveitar os modelos atuais e importar apenas malhas, materiais e texturas selecionados do dump fornecido. Foram confirmados os conjuntos Escape_2TP/4C/150/Cano/Lata/Racing/Start/Torpedo, frentes Titan e bolhas. Não importar scripts, física ou o projeto inteiro.
- Um catálogo estável por categoria/variante, com compatibilidade por moto e adaptação documentada. Peças originais são grupos de renderers/submalhas, não ossos. Separar geometria agrupada quando necessário; nunca ocultar uma roda, chassi, motor ou mão por confusão de nomes.
- Montagens em coordenadas locais do modelo, com entrada/saída de escapamento e envelopes de encaixe. Usar geometria e transformações verificadas, sem posicionar escapes apenas pelo centro de um bounds. A boca do efeito acompanha a variante instalada. Um adaptador geométrico pode fechar a ligação no coletor quando a variante precisar.
- Frentes/bolhas substitutas usam o ponto de montagem e parent de direção da moto. Rabeta conserva banco/subestrutura e integração com desgaste; remover carenagem não cria um banco flutuante sem acabamento.
- Variantes só entram no catálogo público depois de conferidas no modelo correspondente. Nenhuma promessa de todas as peças em todas as motos; compatibilidade é específica e visível.

## Estado e persistência

Expandir o arquivo de personalização existente com versão e lista de slots/variantes estáveis. Migrar escolhas anteriores de cor e retirada. Sem destruir materiais compartilhados. Peças substitutas também podem receber cor/acabamento. Original/sem peça são escolhas explícitas. Restaurar tudo limpa montagens e pintura. Remotos jamais carregam ou gravam PlayerPrefs locais.

## Rede

Preservar o pacote rápido de movimento. Adicionar mensagem de configuração confiável, versionada e limitada em tamanho para peças/cores/acabamentos e remap detalhado. Enviar em mudanças e fornecer os snapshots correntes a quem entra depois. Cache no host, identidade atribuída pelo transporte, validação de índices/IDs/limites, tolerância a mensagens cortadas e versão incompatível.

Snapshot identifica moto e revisão. Receber antes do spawn é permitido; aplicar depois da montagem ou troca. Evitar reaplicar malhas por quadro. Não carregar preferências do dono local no modelo remoto. Manter sincronização existente de desgaste, Athlon, efeitos, piloto, farol e pintura geral; incluir nível de combustível sem simular consumo remoto.

## Verificação e entrega

- Inventário com origem exata das malhas importadas e pontos de encaixe por moto.
- Editor/Play Mode: seis motos; original, removida e alternativa em cada slot compatível; efeitos na nova ponteira; banco e desgaste preservados; pintura e remontagem persistem.
- Codec e mensagens: limites, conteúdo inválido, troca de moto, snapshot anterior ao spawn, jogador que entra depois e independência de preferências remotas.
- Teste reproduzível de dois processos usando transporte local (sem depender de conta Relay), exercitando host/cliente e reentrada. Não anunciar validação multiplayer baseada somente em serialização.
- Capturas desktop e telefone da seleção/montagem e peças efetivas; revisão visual independente.
- Build Windows final com a mesma revisão de código, documentação de controles/compatibilidade e limitações observadas. Não publicar nem fazer push sem solicitação.

## Plano de execução

1. Inventariar e importar variantes reais; conferir orientação e materiais em cena isolada.
2. Criar slots, extração de geometria original, adaptadores e persistência migrável.
3. Implementar sincronização confiável e completar montagem remota.
4. Reformular o fluxo de montagem, prévia e pintura.
5. Validar encaixes, rede em dois processos, regressões e build; salvar evidências.

Alternativas descartadas: apenas renomear/recolorir o mesmo escape não entrega a variedade solicitada; importar prefabs completos do dump traria scripts ausentes e alteraria as motos/controles existentes; mandar JSON completo a cada pacote de movimento desperdiçaria banda e aumentaria fragmentação.
