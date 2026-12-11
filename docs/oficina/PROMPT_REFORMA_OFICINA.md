KXMOTOS | REFORMA COMPLETA DA OFICINA, RASPAGEM, DESGASTE, PINTURAS E TEXTURAS
1. MISSÃO PRINCIPAL
Trabalhe diretamente no projeto Unity localizado em:
`C:\Users\kx\Downloads\Jogo Motos 2\KxMotos`
Realize uma reforma completa, profissional e funcional dos sistemas de oficina, montagem modular, personalização, raspagem, faíscas, desgaste, pinturas, materiais e texturas das motocicletas.
Responda em português do Brasil.
Execute efetivamente todas as alterações necessárias no projeto. Utilize a Unity na versão registrada em `ProjectSettings/ProjectVersion.txt` e utilize o Blender sempre que houver necessidade de corrigir, separar, reconstruir, modelar, adaptar ou reexportar componentes.
Não quero apenas sugestões, exemplos, protótipos, diagnósticos, códigos isolados ou relatórios sobre o que deveria ser feito. Quero a implementação real, integrada ao funcionamento normal do jogo.
Os quatro objetivos principais são:

1. Reformular completamente a montagem modular da oficina, permitindo retirar, substituir e reinstalar peças sem gerar inconsistências.
2. Implementar faíscas extremamente realistas nas pedaleiras e nas rabetas, originadas exclusivamente nos pontos físicos de raspagem.
3. Implementar raspagem e desgaste progressivo e localizado das rabetas, considerando corretamente a presença ou ausência de garupa.
4. Reformular pinturas, materiais e texturas das sete motocicletas, com ampla personalização de cores e acabamentos de alta qualidade.

A prioridade máxima é corrigir a montagem das peças.
Nenhum componente deve permanecer flutuando, deslocado, duplicado, atravessando outra peça ou funcionando sem possuir uma estrutura física correspondente.
O resultado deve funcionar na oficina, na rua, durante a pilotagem, após recarregar o jogo e no multiplayer.
2. ESTRATÉGIA DE EXECUÇÃO E ECONOMIA DE RECURSOS
Execute este projeto de maneira inteligente, organizada, objetiva e eficiente, preservando a capacidade de processamento, a janela de contexto e o limite de utilização disponível.
O objetivo é maximizar a quantidade e a qualidade das implementações efetivamente concluídas, e não a quantidade de agentes utilizados.
2.1. Utilização de agentes

* Utilize o agente principal como responsável pela implementação, integração, testes e revisão.
* Priorize a execução direta, sem delegações desnecessárias.
* Utilize subagentes somente quando houver benefício técnico concreto.
* Limite a utilização a, no máximo, dois subagentes simultaneamente.
* Não existe quantidade mínima obrigatória de subagentes.
* Não crie agentes separados para atividades simples que o agente principal consegue resolver eficientemente.
* Não distribua tarefas que dependam dos mesmos arquivos entre diferentes agentes simultaneamente.
* Evite análises duplicadas, investigações repetidas e resultados redundantes.
* Centralize as decisões arquiteturais e a integração no agente principal.

2.2. Otimização da execução

* Reutilize sistemas existentes sempre que estiverem tecnicamente adequados.
* Não reconstrua funcionalidades inteiras quando uma correção localizada resolver o problema.
* Automatize tarefas repetitivas entre as motocicletas.
* Utilize ferramentas, scripts de autoria e testes automatizados para auditorias em massa.
* Leia inicialmente apenas os arquivos relacionados à etapa atual, expandindo a investigação conforme as dependências identificadas.
* Evite pesquisas externas quando as informações necessárias já estiverem disponíveis no projeto.
* Evite explicações extensas durante a execução.
* Priorize alterações reais, compilação, testes e correções.
* Não produza documentação excessiva antes de implementar.
* Agrupe alterações relacionadas para evitar recompilações e reimportações desnecessárias.
* Não atualize a versão da Unity, pacotes ou dependências sem necessidade técnica comprovada.
* Não diminua a qualidade das funcionalidades para economizar recursos.

2.3. Ordem obrigatória de execução
Execute nesta ordem, respeitando as dependências técnicas:
ETAPA 1: Auditoria inicial, identificação dos sistemas existentes e backup.
ETAPA 2: Correção da arquitetura de montagem modular e das dependências da oficina.
ETAPA 3: Correção individual das peças e variantes das sete motocicletas.
ETAPA 4: Implementação e calibração do sistema físico de raspagem e faíscas.
ETAPA 5: Implementação do desgaste localizado e progressivo das rabetas.
ETAPA 6: Implementação e correção das pinturas, materiais, texturas e acabamentos.
ETAPA 7: Validação da persistência e da sincronização multiplayer de todos os sistemas alterados.
ETAPA 8: Testes de regressão, desempenho e compatibilidade.
ETAPA 9: Auditoria final, correção das inconsistências restantes e entrega.
Considere persistência e multiplayer durante o desenvolvimento de cada sistema, evitando criar funcionalidades que precisem ser completamente reconstruídas posteriormente para suportar essas integrações.
Ao concluir uma etapa, prossiga automaticamente para a próxima.
Não interrompa a execução para pedir minha autorização sobre decisões técnicas que possam ser resolvidas mediante análise, implementação e teste.
Se encontrar um impedimento externo real, registre-o e continue trabalhando nas demais tarefas que não dependem dele.
3. CONTINUIDADE DA EXECUÇÃO E PRESERVAÇÃO DO CONTEXTO
Crie, na raiz do projeto, o arquivo:
`REFORMA_OFICINA_PROGRESSO.md`
Mantenha nesse arquivo um registro objetivo contendo:

* Etapas e requisitos deste prompt.
* Status de cada tarefa.
* Arquivos modificados.
* Problemas e causas identificados.
* Decisões técnicas relevantes.
* Correções realizadas.
* Testes executados.
* Resultados obtidos.
* Pendências.
* Próxima tarefa a executar.
* Localização dos backups e evidências.

Utilize os seguintes estados:

* PENDENTE.
* EM IMPLEMENTAÇÃO.
* IMPLEMENTADO, AGUARDANDO VALIDAÇÃO.
* VALIDADO.
* BLOQUEADO.

Uma tarefa implementada, mas ainda não testada, não deve ser classificada como validada.
Atualize o arquivo após cada etapa significativa, sem transformar o registro em um relatório excessivamente extenso.
Preserve também uma cópia deste prompt no projeto, caso ele ainda não esteja armazenado localmente.
Em caso de compactação, reinicialização ou recuperação de contexto, consulte imediatamente o prompt original e o arquivo de progresso.
Retome a execução exatamente do ponto registrado.
Caso identifique aproximação de um limite de utilização ou contexto, preserve as alterações válidas, atualize o progresso e registre precisamente o próximo passo.
Não reinicie investigações, implementações ou testes já concluídos e devidamente validados, salvo quando uma alteração posterior justificar sua repetição.
Não considere a reforma concluída somente porque parte dos sistemas foi implementada.
4. MOTOCICLETAS E ESCOPO OBRIGATÓRIO
Realize todas as verificações e implementações nas sete motocicletas atualmente previstas no catálogo:

1. Yamaha XJ6F.
2. Honda CB500X.
3. Honda Twister 300.
4. BMW S1000RR.
5. MV Agusta Brutale 1000 Serie Oro.
6. Honda Africa Twin CRF1100L.
7. Ducati Streetfighter V4 S.

Confirme os identificadores reais, prefabs e configurações de cada motocicleta no projeto.
Diferencie motocicletas ativas de modelos antigos, experimentais ou desabilitados que ainda estejam armazenados nos arquivos.
Não aplique configurações genéricas ignorando as diferenças de geometria, ergonomia, estrutura, suspensão, materiais e montagem de cada modelo.
Crie uma arquitetura reutilizável para futuras motocicletas, utilizando perfis e configurações individuais quando necessário.
Para cada motocicleta e família de peças, determine:

* Peças disponíveis.
* Peças removíveis.
* Peças substituíveis.
* Variantes compatíveis.
* Dependências geométricas.
* Dependências funcionais.
* Pontos de fixação.
* Restrições reais de montagem.
* Estado de validação.

Não classifique uma peça como incompatível apenas porque sua malha está atualmente unificada com outra.
Quando necessário, utilize o Blender para separar corretamente os componentes, reconstruir a região exposta ou criar uma variante completa e funcional.
Uma operação somente poderá ser considerada indisponível quando existir uma limitação concreta, investigada e documentada.
Dê atenção especial à frente da Yamaha XJ6F e aos baús e suportes da Honda Africa Twin.
5. AUDITORIA INICIAL, BACKUP E PROTEÇÃO DO PROJETO
Antes de realizar alterações, investigue a arquitetura atual e identifique os sistemas que já estão funcionando.
5.1. Backup

* Verifique o status do Git, caso esteja disponível.
* Preserve alterações existentes realizadas pelo usuário ou por outras ferramentas.
* Não descarte modificações anteriores.
* Crie um ponto de recuperação identificável.
* Preserve os arquivos efetivamente alterados, incluindo scripts, cenas, prefabs, materiais, texturas, arquivos de autoria e configurações.
* Preserve os arquivos `.meta`, GUIDs e referências serializadas da Unity.
* Não execute operações destrutivas de Git ou restaurações generalizadas.
* Registre a localização do backup no arquivo de progresso.

Evite copiar caches e arquivos regeneráveis desnecessariamente.
5.2. Sistemas que devem ser investigados
Localize e confirme a responsabilidade dos seguintes sistemas, considerando os nomes e estruturas reais encontrados no projeto:
Oficina e personalização:

* `MotoMontagem`
* `MotoPecasSlots`
* `MotoOficinaPerfil`
* `MotoPersonalizacao`
* `MotoVisual`
* `HudOficina`
* Perfis e referências das peças.
* Sistema de prévia.
* Ferramentas em `Tools/Oficina`.

Ergonomia e posicionamento:

* `MotoErgonomia`
* Contatos do piloto e do garupa.
* Pedaleiras.
* Assentos.
* Âncoras e pontos de posicionamento.
* Sistema MOLEJO.

Raspagem e desgaste:

* `CorteRabeta`
* `TampaRabeta`
* `RabetaDesgastavel`
* `ScrapeFx`
* Controladores das motocicletas.
* Suspensão.
* Colisões.

Escapamentos:

* `EscapeModelos`
* `EscapePeca`
* `EscapeSistema`
* Áudio.
* Emissores.
* Calor.
* Fumaça.
* Chamas e estalos.

Eletrônica e iluminação:

* `KxIluminacaoMoto`
* `KxMotoEletronica`
* `KxPainelOLED`
* Faróis.
* Lanternas.
* Setas.
* Painéis.

Multiplayer e persistência:

* `KxOnlineOficina`
* Salvamento das configurações.
* Salvamento das pinturas.
* Reconstrução das motocicletas remotas.
* Troca de modelo.
* Respawn.
* Ciclo de vida das instâncias.

Confirme se esses sistemas existem com os nomes indicados. Não invente componentes ou referências caso a arquitetura real seja diferente.
5.3. Identificação dos defeitos
Reproduza brevemente os problemas existentes antes de corrigi-los.
Identifique a origem de cada problema, especialmente:

* Objetos órfãos.
* Hierarquias incorretas.
* Componentes duplicados.
* Suportes sem peças.
* Peças sem suportes.
* Colliders invisíveis.
* Luzes sem componentes físicos.
* Emissores deslocados.
* Referências quebradas.
* Materiais incorretos.
* Interferências entre componentes.
* Problemas durante esterço ou compressão da suspensão.

Registre a combinação que provoca o defeito e capture evidências representativas antes da correção.
6. REFORMULAÇÃO COMPLETA DA OFICINA E MONTAGEM MODULAR
A oficina deve funcionar como um sistema real de montagem, desmontagem, substituição e personalização de motocicletas.
Não quero apenas ocultar objetos visualmente.
Quero que cada componente possua uma relação correta com sua estrutura de fixação, dependências físicas e funcionalidades.
6.1. Arquitetura modular
Cada peça ou variante deve possuir uma definição consistente contendo, conforme necessário:

* Identificador estável.
* Motocicleta compatível.
* Categoria.
* Variante.
* Estrutura responsável.
* Ponto de montagem.
* Transformação local.
* Dependências.
* Incompatibilidades.
* Renderers.
* Colliders.
* Materiais.
* Emissores.
* Luzes.
* Referências funcionais.
* Pontos de contato.
* Configuração original.

Reutilize a arquitetura existente quando possível.
Evite manter sistemas paralelos executando a mesma responsabilidade.
Cada objeto deve possuir um único conjunto responsável por sua existência e visibilidade.
6.2. Hierarquia e fixação
Identifique corretamente onde cada componente deve permanecer conectado:

* Chassi.
* Subchassi.
* Guidão.
* Garfo.
* Mesa de direção.
* Suspensão.
* Balança.
* Rodas.
* Motor.
* Carenagens.
* Suportes específicos.

Um retrovisor preso ao guidão deve acompanhar o guidão.
Uma carenagem presa ao chassi deve acompanhar o chassi.
Um componente preso ao garfo deve acompanhar corretamente seu esterço e movimento de suspensão.
Não permita que uma peça acompanhe uma articulação incorreta.
Revise pivôs, eixos, escalas, posicionamentos locais e referências durante a importação e exportação.
6.3. Remoção e reinstalação
Ao remover uma peça, identifique todos os elementos que dependem exclusivamente dela.
Inclua, quando aplicável:

* Parafusos.
* Arruelas.
* Abraçadeiras.
* Adaptadores.
* Suportes.
* Buchas.
* Chicotes.
* Refletores.
* Luzes.
* Colliders.
* Partículas.
* Emissores sonoros.
* Interfaces.
* Scripts associados.

Uma peça dependente não deve continuar flutuando após a remoção de seu suporte.
Entretanto, componentes compartilhados devem permanecer quando ainda possuírem função e fixação física válida.
Ao reinstalar uma peça, restaure todos os componentes necessários sem duplicações.
A mesma configuração aplicada repetidamente deve produzir exatamente o mesmo resultado.
6.4. Correções de geometria no Blender
Utilize o Blender sempre que necessário para:

* Separar malhas que estejam incorretamente unificadas.
* Corrigir pivôs.
* Ajustar escalas.
* Corrigir orientação de faces.
* Corrigir normais e tangentes.
* Melhorar UVs.
* Separar materiais.
* Reconstruir superfícies escondidas.
* Criar acabamentos internos.
* Fechar extremidades de tubos e suportes quando apropriado.
* Criar variantes completas.
* Corrigir interpenetrações.
* Adaptar pontos de montagem.

Não aceite superfícies transparentes, partes incompletas ou buracos indevidos que se tornem visíveis após remover uma peça.
Inspecione as motocicletas em todos os ângulos, inclusive por baixo, por trás e nas regiões normalmente escondidas pelas carenagens.
6.5. Dependências entre componentes
Implemente regras de dependência específicas para cada motocicleta.
Exemplos:

* Uma bolha que depende de uma carenagem removida deve sair junto ou utilizar uma montagem alternativa válida.
* Uma seta que depende de um suporte removido deve ser removida ou utilizar outro suporte devidamente modelado.
* Uma lanterna não deve continuar iluminando quando seu conjunto inteiro estiver ausente.
* Um painel removido não deve deixar vidro, carcaça ou interface flutuando.
* Um escapamento substituído deve atualizar seus pontos de emissão.

A oficina deve mostrar corretamente as consequências de cada escolha antes de aplicá-la.
Ao cancelar uma personalização, restaure integralmente a configuração anterior.
Ao confirmar, atualize de maneira consistente a montagem, os sistemas dependentes, o salvamento e a sincronização.
6.6. Interface da oficina
Integre todas as funcionalidades ao HUD existente.
Utilize nomes claros e específicos para cada operação.
Diferencie ações como:

* Retirar placa.
* Retirar suporte de placa.
* Instalar eliminador.
* Trocar rabeta.
* Remover retrovisores.
* Remover bolha.
* Retirar carenagem frontal.
* Trocar conjunto frontal.
* Remover painel.
* Retirar baús.
* Remover bagageiros.
* Instalar escapamento.
* Utilizar somente o cano.

Mostre apenas opções realmente compatíveis com a motocicleta selecionada.
Quando uma escolha implicar a remoção ou substituição de outra peça, informe essa dependência.
A prévia deve permitir girar a motocicleta e verificar os encaixes.
As opções de aplicar, cancelar e restaurar original devem funcionar corretamente.
7. CORREÇÕES OBRIGATÓRIAS POR FAMÍLIA DE PEÇAS
7.1. Retrovisores
Implemente a retirada e reinstalação dos retrovisores nas motocicletas compatíveis.
Verifique:

* Lentes.
* Hastes.
* Carcaças.
* Adaptadores.
* Parafusos.
* Suportes.
* Reflexos.
* Pontos de fixação.

A remoção individual poderá ser disponibilizada quando a geometria e os sistemas permitirem.
Ao retirar os retrovisores, não deixe lentes, hastes ou reflexos flutuando.
Ao reinstalar, restaure o funcionamento correto sem duplicar componentes.
Valide em primeira pessoa, terceira pessoa, esterço completo e grau.
7.2. Placa, eliminador, paralama e rabeta
Separe corretamente:

* Placa.
* Suporte de placa.
* Luz da placa.
* Refletor.
* Eliminador.
* Paralama.
* Rabeta.
* Lanterna traseira.
* Componentes estruturais.

Retirar a placa não deve necessariamente remover toda a rabeta.
Retirar a rabeta não deve eliminar componentes estruturais que precisam permanecer.
Crie variantes traseiras completas, com acabamento nas regiões expostas.
Verifique especialmente:

* Subchassi.
* Bordas do banco.
* Suportes.
* Buchas.
* Fixações.
* Lanterna.
* Espaço para o pneu traseiro.
* Curso da suspensão.
* Assento e pedaleiras do garupa.

Nenhuma variante poderá deixar o pneu atravessando o paralama ou a rabeta durante a compressão da suspensão.
Atualize os pontos físicos de raspagem conforme a variante instalada.
Uma rabeta ausente não pode continuar emitindo faíscas ou acumulando desgaste.
7.3. Frente, carenagem e bolha
Realize uma investigação especial na Yamaha XJ6F.
Identifique corretamente:

* Carenagem frontal.
* Máscara.
* Bolha.
* Faróis.
* Setas.
* Painel.
* Radiador.
* Chicotes.
* Suportes.
* Componentes estruturais.

Implemente uma opção de frente removida ou simplificada, com acabamento profissional e montagem fisicamente coerente.
Caso a remoção revele regiões incompletas, reconstrua essas regiões no Blender antes de disponibilizar a opção.
Realize a mesma auditoria nas outras seis motocicletas.
Diferencie componentes presos ao chassi daqueles que acompanham a direção.
Verifique a folga de:

* Pneu dianteiro.
* Garfo.
* Guidão.
* Manoplas.
* Manetes.
* Cabos.
* Painel.
* Carenagens.

Teste o esterço nos dois batentes e a compressão da suspensão.
Valide as combinações permitidas de frente, bolha, retrovisores, setas e painel.
Não permita faróis, luzes, carenagens ou suportes flutuando.
7.4. Escapamentos e opção “Só o cano”
Revise integralmente os escapamentos das sete motocicletas.
A opção “Só o cano” deve representar uma configuração real de escapamento sem o abafador ou a seção correspondente.
Toda motocicleta que oferecer uma opção equivalente a “Sem escapamento” na oficina deve receber pelo menos uma variante adequada de “Só o cano”, salvo impedimento geométrico concreto e documentado.
Não quero uma motocicleta com o escapamento simplesmente desaparecendo.
Cada configuração deve possuir:

* Tubulação contínua.
* Coletores coerentes.
* Curvas adequadas.
* Conexões.
* Emendas.
* Espessura visual.
* Interior modelado.
* Boca de saída aberta.
* Suportes necessários.
* Acabamento nas transições.

Investigue a geometria individual de cada motocicleta e utilize referências visuais reais quando necessário.
Corrija tubos incompletos, transparentes, atravessando peças ou terminando incorretamente.
Dê atenção especial aos escapamentos duplos e aos modelos com tubulações complexas.
Revise as folgas entre o escapamento e:

* Motor.
* Balança.
* Pneu.
* Carenagens.
* Pedaleiras.
* Pés do piloto.
* Pés do garupa.

Verifique com a suspensão comprimida e os dois ocupantes posicionados.
Remova suportes e abraçadeiras que pertenciam exclusivamente à peça substituída.
Reposicione corretamente os emissores de:

* Som espacial.
* Fumaça.
* Calor.
* Estalos.
* Chamas.
* Outros efeitos existentes.

Todos os efeitos devem utilizar a boca real do escapamento instalado.
Ao restaurar o escapamento original, restaure também seus pontos de emissão.
Preserve os sons específicos de cada motocicleta e a variação sonora correspondente à configuração de escapamento.
Não substitua os sons individuais por um áudio genérico.
Preserve as regras existentes de RPM, carga, temperatura e demais parâmetros do motor.
7.5. Setas e iluminação
Permita remover setas dianteiras e traseiras quando a montagem permitir.
Identifique setas independentes e setas integradas em:

* Retrovisores.
* Carenagens.
* Lanternas.
* Outros conjuntos.

Ao remover uma seta, trate sua lente, corpo, suporte, material emissivo, reflexos e luzes correspondentes.
Não permita que uma seta removida continue projetando luz no ambiente.
Quando uma seta estiver integrada a outra peça, disponibilize apenas variantes visualmente e funcionalmente coerentes.
Preserve os demais sistemas de iluminação que não dependam da peça removida.
7.6. Painéis das motocicletas
Revise os painéis físicos de todas as motocicletas.
Ao remover o painel, retire seus componentes exclusivos, incluindo:

* Carcaça.
* Vidro.
* Visor.
* Suporte exclusivo.
* Materiais emissivos.
* Interface world-space.
* Efeitos associados.

O HUD principal do jogo e a telemetria da motocicleta devem continuar funcionando.
Ao reinstalar o painel, valide:

* Partida.
* Velocidade.
* RPM.
* Marcha.
* Avisos.
* Indicadores.
* Brilho.
* Funcionamento diurno e noturno.

Verifique se existem painéis antigos e novos sobrepostos ou duplicados.
Deve existir somente o conjunto correspondente à configuração selecionada.
7.7. Baús e bagageiros
A Honda Africa Twin CRF1100L deve receber atenção especial.
Identifique os baús e sistemas de bagagem realmente existentes no modelo:

* Baús laterais.
* Baú superior.
* Bases.
* Racks.
* Bagageiros.
* Travas.
* Adaptadores.
* Suportes.

Permita retirar os baús mantendo seus suportes quando estes constituírem uma montagem válida.
Disponibilize também a remoção completa da estrutura quando houver uma variante devidamente acabada.
Ao remover um baú, retire seus colliders e componentes exclusivos.
Verifique:

* Área exposta.
* Folga com o pneu.
* Escapamento.
* Rabeta.
* Banco.
* Pedaleiras.
* Posição do garupa.
* Curso da suspensão.

Teste entrada e saída dos ocupantes, curvas, frenagem, lombadas e grau.
Não comprometa o posicionamento do garupa nas configurações compatíveis.
Caso uma combinação realmente inviabilize o transporte do garupa, trate essa incompatibilidade de forma explícita na oficina.
8. SISTEMA FÍSICO DE RASPAGEM E FAÍSCAS REALISTAS
Reformule completamente a raspagem das pedaleiras e das rabetas.
O efeito deve apresentar comportamento físico convincente, proporcional e visualmente realista.
Não utilize apenas o ângulo de inclinação ou de grau para determinar a emissão de faíscas.
8.1. Pontos físicos de contato
Identifique os pontos reais de raspagem em cada motocicleta e variante.
Nas pedaleiras, considere:

* Ponta da pedaleira esquerda.
* Ponta da pedaleira direita.
* Pino raspador.
* Estruturas metálicas realmente expostas.

Nas rabetas, considere:

* Ponta traseira.
* Proteções.
* Raspadores metálicos.
* Suportes.
* Demais regiões que possam efetivamente tocar o chão.

Cada ponto deve pertencer à peça que o contém.
A posição deve acompanhar corretamente a movimentação e transformação do componente.
Ao retirar ou substituir uma peça, atualize seus pontos de contato.
Não utilize posições genéricas iguais para todas as motocicletas.
8.2. Detecção física
Utilize informações reais de:

* Posição da peça.
* Orientação da motocicleta.
* Suspensão.
* Contato com a superfície.
* Normal da superfície.
* Velocidade linear.
* Velocidade angular.
* Velocidade tangencial relativa.
* Intensidade de contato, quando disponível.
* Material da peça.
* Material da superfície.

Aproveite os sistemas de contato existentes quando representarem corretamente a região física.
Quando necessário, utilize consultas físicas próprias, com alcance, frequência e quantidade controlados.
Ignore colliders da própria motocicleta, ocupantes, rodas e triggers que não representem superfícies válidas.
Diferencie uma raspagem contínua de uma batida breve ou contato sem deslizamento.
Não gere faíscas quando:

* Não houver contato físico válido.
* A peça estiver afastada do chão.
* A motocicleta estiver no ar, sem contato da peça com uma superfície.
* A motocicleta estiver parada, sem atrito suficiente.
* A peça estiver removida.
* O material não justificar a emissão metálica.

A inclinação pode auxiliar a investigação do contato, mas nunca deve substituir sua confirmação.
Utilize filtragem e histerese adequadas para evitar emissão intermitente incorreta, sem manter o efeito depois que o contato terminar.
8.3. Direção e aparência das faíscas
As faíscas devem nascer exatamente na região física que está raspando.
A direção deve acompanhar predominantemente o sentido contrário ao deslizamento relativo, com dispersão coerente junto à superfície.
Calibre:

* Quantidade.
* Intensidade.
* Tamanho.
* Velocidade inicial.
* Direção.
* Dispersão.
* Tempo de vida.
* Brilho.
* Cor.
* Ricochete.
* Resposta ao atrito.

Uma raspagem leve deve gerar poucas partículas.
Uma raspagem metálica mais intensa e sustentada poderá gerar uma emissão maior, desde que proporcional.
Não quero faíscas exageradas, semelhantes a fogos de artifício.
Não permita:

* Jatos saindo de regiões incorretas.
* Faíscas gigantes.
* Chamas contínuas durante uma raspagem comum.
* Trilhas suspensas no ar.
* Clarões excessivos.
* Partículas atravessando o personagem de forma evidente.
* Efeitos que prejudiquem a visão da pista.

Valide durante o dia, à noite, em primeira pessoa e terceira pessoa.
8.4. Comportamento por material
Diferencie corretamente o contato entre:

* Metal e asfalto.
* Metal e concreto.
* Plástico e asfalto.
* Borracha e superfície.
* Terra.
* Superfícies molhadas.
* Outros materiais de pista existentes.

Plástico não deve produzir automaticamente o mesmo efeito de metal raspando.
Quando uma região plástica proteger uma camada metálica, a aparência metálica somente deve surgir quando a camada correspondente realmente existir e estiver exposta.
Utilize respostas visuais e sonoras coerentes com cada material.
8.5. Pedaleiras esquerda e direita
Implemente controle independente para cada lado.
A raspagem da pedaleira esquerda deve produzir efeitos exclusivamente na esquerda.
A raspagem da pedaleira direita deve produzir efeitos exclusivamente na direita.
Durante mudanças rápidas de inclinação, encerre corretamente o efeito do lado que deixou de tocar o chão.
Não permita que ambas emitam partículas apenas porque a motocicleta atingiu determinado ângulo.
8.6. Integração sonora e desempenho
Reutilize os sistemas de partículas e áudio existentes quando forem adequados.
Diferencie:

* Raspagem de pedaleiras.
* Raspagem de rabeta.
* Derrapagem de pneus.
* Efeitos do escapamento.
* Impactos.

Evite emissores duplicados.
Quando houver suporte técnico, relacione o áudio da raspagem ao material, velocidade tangencial e intensidade do contato.
Utilize reutilização de partículas e emissores quando apropriado, evitando instanciações desnecessárias e alocações recorrentes.
9. SISTEMA DE RASPAGEM E DESGASTE DAS RABETAS
Implemente um sistema de desgaste progressivo, localizado, visualmente convincente e persistente.
9.1. Identificação da região de raspagem
Para cada motocicleta e variante de rabeta:

* Identifique qual região realmente toca o chão.
* Determine qual componente entra em contato primeiro.
* Analise as diferenças de geometria.
* Considere a suspensão e as trajetórias reais da motocicleta.
* Diferencie plástico, banco, suporte metálico e protetores.
* Calibre os pontos físicos de raspagem.

O desgaste não deve ser ativado simplesmente porque o jogador atingiu determinado ângulo durante o grau.
Ele deve depender de contato físico e atrito reais.
9.2. Evolução do desgaste
Considere:

* Duração da raspagem.
* Distância tangencial percorrida.
* Intensidade do contato.
* Material da peça.
* Material do chão.
* Região atingida.
* Estado de desgaste anterior.

A evolução deve ser progressiva.
Conforme a composição real da peça, implemente estágios como:

1. Marcas superficiais.
2. Pequenos riscos.
3. Alteração localizada de brilho e rugosidade.
4. Desgaste da pintura.
5. Exposição do material inferior.
6. Desgaste avançado nas regiões compatíveis.

Não exponha metal em uma região que seja inteiramente plástica.
Não aplique desgaste em toda a rabeta quando apenas sua extremidade está raspando.
As marcas devem acompanhar a direção e localização do contato.
Defina limites coerentes para evitar acúmulo infinito, valores inválidos ou resultados visualmente absurdos.
9.3. Representação visual
Utilize a solução mais adequada à arquitetura existente, podendo incluir:

* Máscaras UV.
* Propriedades de materiais.
* Texturas de desgaste.
* Variações de rugosidade.
* Camadas de pintura.
* Decais locais, quando apropriados.

As marcas devem permanecer vinculadas à peça, acompanhando corretamente seus movimentos.
Evite:

* Z-fighting.
* Texturas projetadas incorretamente no mundo.
* Riscos flutuantes.
* Repetições evidentes.
* Esticamento de UV.
* Desaparecimento inconsistente por distância.
* Desgaste uniforme em regiões que não tocaram o chão.

O jogador deve conseguir visualizar o desgaste ao observar a motocicleta parada na oficina.
Reutilize `RabetaDesgastavel` e os sistemas atuais quando tecnicamente adequado.
9.4. Persistência do desgaste
Associe o desgaste à identidade correta da motocicleta e da variante.
O desgaste deve permanecer consistente após:

* Sair da oficina.
* Retornar à rua.
* Trocar de motocicleta.
* Reabrir a oficina.
* Dar respawn.
* Reiniciar o jogo.
* Reconstruir a motocicleta no multiplayer.

Uma rabeta nova não deve receber automaticamente o desgaste de outra peça.
Ao reinstalar uma variante anteriormente desgastada, restaure seu estado conforme as regras de propriedade e persistência existentes.
Mantenha pintura e desgaste como estados distintos.
Repintar uma peça não deve reparar automaticamente danos estruturais, caso esse tipo de dano exista.
Se houver sistema de reparo, integre o desgaste corretamente a ele.
Restaurar a montagem original e reparar uma peça devem permanecer operações distintas.
9.5. Com garupa e sem garupa
Realize testes nas duas condições.
Considere:

* Carga adicional.
* Compressão da suspensão.
* Geometria da traseira.
* Posição do centro de massa conforme a física existente.
* Ângulo real da motocicleta.
* Ponto efetivo de contato.
* Posicionamento do piloto.
* Posicionamento do garupa.

A presença do garupa deve afetar a raspagem somente através das alterações físicas realmente modeladas pelo controlador.
Não aumente artificialmente a emissão de partículas apenas porque existe um segundo ocupante.
Não simule desgaste sem contato válido.
Verifique a posição do garupa durante:

* Entrada do grau.
* Manutenção do grau.
* Pico de inclinação.
* Raspagem.
* Retorno ao chão.

As partículas e marcas devem permanecer na região correta da motocicleta, evitando interferências visuais indevidas com os ocupantes.
Preserve o sistema MOLEJO e o posicionamento corporal existente.
10. REFORMULAÇÃO DAS PINTURAS, MATERIAIS E TEXTURAS
Melhore significativamente a qualidade visual das sete motocicletas.
Quero pinturas extremamente bonitas, realistas, personalizáveis e coerentes com motocicletas reais, sem comprometer o desempenho.
10.1. Personalização de cores
Implemente um sistema abrangente de seleção de cores.
Inclua:

* Paletas prontas.
* Seletor personalizado.
* Entrada RGB ou HEX.
* Cores claras.
* Cores escuras.
* Cores neutras.
* Cores saturadas.
* Cores personalizadas livremente pelo jogador.

Permita personalização independente das regiões compatíveis de cada motocicleta, como:

* Tanque.
* Carenagens.
* Aletas.
* Paralamas.
* Rabeta.
* Faixas.
* Acabamentos.

Preserve regiões com pinturas de dois ou mais tons.
Não aplique a mesma cor indiscriminadamente em todos os materiais.
10.2. Tipos de acabamento
Implemente os seguintes acabamentos onde forem visualmente e tecnicamente adequados:

* Brilhante.
* Fosco.
* Acetinado.
* Metálico.
* Perolizado.
* Anodizado.
* Cromado.
* Acabamentos especiais compatíveis.

O acabamento metálico deve apresentar resposta coerente à iluminação e aos reflexos.
O perolizado deve apresentar variação discreta conforme o ângulo de visão.
O acabamento fosco deve possuir reflexos controlados.
O acabamento brilhante deve apresentar aparência de pintura com verniz.
O anodizado deve ser aplicado em metais apropriados.
Não transforme todas as superfícies em materiais semelhantes a plástico, espelho ou metal polido.
10.3. Materiais que devem ser preservados
A personalização não deve alterar incorretamente:

* Pneus.
* Borrachas.
* Bancos.
* Couro.
* Vidros.
* Discos de freio.
* Parafusos.
* Motor.
* Alumínio.
* Fibra de carbono.
* Componentes elétricos.
* Lanternas.
* Faróis.
* Painéis.

Preserve adesivos, emblemas, logotipos e detalhes de fábrica conforme a configuração de pintura.
Quando existirem camadas separadas, mantenha suas máscaras corretamente organizadas.
10.4. Qualidade PBR
Identifique o pipeline de renderização utilizado pelo projeto.
Utilize materiais fisicamente coerentes e compatíveis com ele.
Revise, quando aplicável:

* Base Color.
* Metallic.
* Roughness ou Smoothness.
* Normal Map.
* Ambient Occlusion.
* Máscaras de pintura.
* Emissão.
* Verniz.
* Resposta especular.
* Reflexos.
* Mapas auxiliares.

Utilize shaders e materiais existentes quando forem suficientes.
Crie ou adapte soluções específicas somente quando necessário para alcançar os acabamentos solicitados.
Não introduza incompatibilidades com o pipeline atual.
10.5. Texturas e UVs
Revise a qualidade das texturas das sete motocicletas.
Verifique:

* Resolução.
* Densidade de pixels.
* Escala.
* Compressão.
* Mipmaps.
* Emendas.
* Recortes.
* Orientação.
* Esticamentos.
* Repetições.
* Qualidade próxima à câmera.

Corrija texturas borradas, materiais incoerentes, superfícies excessivamente brilhantes e detalhes que desapareçam indevidamente.
Dê atenção às regiões curvas, quinas, tanque, carenagens e junções entre peças.
Faixas e detalhes que atravessam diferentes componentes devem permanecer alinhados na montagem correspondente.
10.6. Prévia da pintura
A pintura deve ser atualizada em tempo real na oficina.
O jogador deve conseguir girar a motocicleta e visualizar o resultado de cada cor e acabamento.
Valide a aparência sob:

* Luz solar.
* Sombra.
* Iluminação artificial.
* Ambiente noturno.
* Iluminação da oficina.
* Diferentes ângulos de visão.

Ao remover e reinstalar uma peça, restaure sua pintura corretamente.
Ao cancelar a alteração, restaure o estado anterior.
Ao restaurar a configuração original, recupere os materiais e cores correspondentes.
10.7. Desempenho das pinturas
Evite alterar materiais compartilhados de maneira que outras motocicletas recebam a mesma pintura indevidamente.
Utilize propriedades de material, instâncias controladas ou variantes de shader conforme a arquitetura e o desempenho medido.
Não crie novas texturas ou materiais continuamente a cada quadro.
Evite excesso de materiais, variantes de shader e draw calls.
Considere a qualidade visual e os limites de memória para PC e iOS.
Utilize compressão, resolução e configurações específicas por plataforma quando necessário.
11. PERSISTÊNCIA, MULTIPLAYER E CICLO DE VIDA
Todos os sistemas reformulados devem funcionar corretamente tanto na motocicleta local quanto nas motocicletas remotas.
11.1. Persistência
Verifique o salvamento de:

* Peças instaladas.
* Peças removidas.
* Variantes.
* Configurações da oficina.
* Escapamentos.
* Cores.
* Acabamentos.
* Desgaste.
* Estados compatíveis com o sistema existente.

Teste aplicar, cancelar, restaurar original, trocar de motocicleta, dar respawn e reiniciar o jogo.
Preserve os saves anteriores.
Quando for necessário alterar o formato de persistência, implemente uma migração explícita.
Considere valores ausentes, identificadores antigos, variantes removidas e configurações inválidas.
Utilize fallbacks válidos sem apagar indevidamente as personalizações ou o progresso dos jogadores.
11.2. Multiplayer
Integre todos os estados relevantes ao sistema de rede existente.
Sincronize corretamente:

* Montagem.
* Variantes.
* Remoção de peças.
* Pinturas.
* Acabamentos.
* Desgaste.
* Estados visuais relevantes.
* Efeitos de raspagem.
* Configurações de escapamento.

Utilize identificadores estáveis e valide a compatibilidade de cada peça com o modelo recebido.
Reconstrua corretamente as motocicletas remotas quando:

* Um jogador entrar na sala.
* A motocicleta for criada.
* O primeiro estado for recebido.
* Uma peça for substituída.
* A pintura for alterada.
* O jogador trocar de motocicleta.
* Ocorrer respawn.
* Uma instância for reconstruída.

Preserve o suporte aos formatos anteriores que o sistema ainda utilizar.
Evite enviar dados desnecessários continuamente.
Não sincronize individualmente cada partícula, transformação de acessório ou detalhe visual a cada quadro.
Reconstrua os efeitos localmente a partir das informações de rede necessárias e do estado físico disponível.
Valide o comportamento respeitando o limite previsto de até 15 jogadores por sala, quando houver ambiente adequado para isso.
11.3. Ciclo de vida e prevenção de vazamentos
Ao remover ou destruir uma motocicleta, libere corretamente:

* Instâncias.
* Materiais temporários.
* Emissores.
* Partículas.
* Luzes.
* Callbacks.
* Eventos.
* Referências.
* Outros recursos associados.

Não permita efeitos persistentes após:

* Teletransporte.
* Respawn.
* Troca de motocicleta.
* Desmontagem.
* Troca de peça.
* Saída da oficina.

A quantidade de objetos e recursos deve permanecer estável durante operações repetidas de montagem, personalização e cancelamento de prévias.
12. PRESERVAÇÃO DOS SISTEMAS EXISTENTES
Esta reforma não pode comprometer funcionalidades que já foram desenvolvidas e corrigidas anteriormente.
Preserve especialmente:

* Física das motocicletas.
* Aceleração.
* Frenagem.
* Direção.
* Suspensão.
* Física de grau.
* Física de quebrão.
* Sistema MOLEJO.
* Física corporal do piloto.
* Física corporal do garupa.
* Posicionamento dos personagens.
* Contato das mãos com os manetes.
* Posicionamento dos pés nas pedaleiras.
* Posicionamento correto sobre os bancos.
* Animações.
* Câmeras.
* Controles de PC e dispositivos móveis.
* Áudios individuais.
* Variações sonoras dos escapamentos.
* Iluminação.
* Eletrônica.
* Painéis.
* Multiplayer.
* Sistemas de progressão.
* Dados dos jogadores.

Quando uma alteração exigir integração com esses sistemas, realize somente as modificações necessárias.
Não reconstrua sistemas fora do escopo sem justificativa técnica.
Não desative funcionalidades existentes para esconder problemas.
Não utilize soluções paliativas, valores arbitrários sem calibração ou componentes fictícios apenas para fazer uma validação passar.
Corrija a causa real das inconsistências.
13. PLANO OBRIGATÓRIO DE TESTES E VALIDAÇÃO
Execute testes reais durante o desenvolvimento, e não somente após finalizar todas as alterações.
Reutilize testes existentes e crie testes adicionais específicos quando necessário.
Automatize operações repetitivas para reduzir o consumo de contexto e recursos.
13.1. Testes de oficina e montagem
Em cada uma das sete motocicletas, valide:

* Configuração original.
* Cada operação suportada individualmente.
* Cada variante adicionada ou modificada.
* Remoção e reinstalação.
* Restauração original.
* Cancelamento.
* Aplicação repetida.
* Uma configuração com o máximo de peças removíveis compatíveis.
* Combinações com dependências reais.

Dê prioridade às combinações:

* Frente, bolha, retrovisores, setas e painel.
* Rabeta, placa, refletor, lanterna e luz de placa.
* Escapamento, pedaleiras e garupa.
* Baús, suportes, banco, rabeta e roda traseira.

Utilize testes automatizados para verificar todas as operações individuais e combinações relevantes.
Não desperdice recursos executando combinações redundantes sem diferenças funcionais, mas não deixe de testar dependências e interações capazes de gerar defeitos.
Verifique:

* Peças flutuantes.
* Peças duplicadas.
* Referências quebradas.
* Colliders indevidos.
* Luzes órfãs.
* Emissores deslocados.
* Suportes incorretos.
* Malhas incompletas.
* Interpenetrações.
* Pivôs.
* Eixos.
* Esterço.
* Curso da suspensão.

Capture evidências representativas em todos os ângulos relevantes.
13.2. Testes de raspagem e faíscas
Execute testes reproduzíveis de:

1. Pedaleira esquerda tocando o chão.
2. Pedaleira direita tocando o chão.
3. Inclinação elevada sem contato.
4. Motocicleta no ar sem contato válido.
5. Motocicleta parada.
6. Raspagem breve.
7. Raspagem sustentada.
8. Raspagem intermitente.
9. Contato em quinas e lombadas.
10. Rabeta original.
11. Rabetas alternativas.
12. Configuração sem o componente raspador.
13. Diferentes materiais de pista disponíveis.
14. Raspagem com garupa.
15. Raspagem sem garupa.
16. Teletransporte e respawn durante ou após a emissão.
17. Troca de peça após raspagem.
18. Visualização diurna e noturna.

Registre os dados necessários para validar:

* Componente responsável.
* Posição real do contato.
* Normal da superfície.
* Velocidade tangencial.
* Material.
* Estado da emissão.
* Intensidade.
* Evolução do desgaste.

Meça a diferença entre o ponto de emissão e o contato físico.
Defina tolerâncias coerentes com as dimensões reais da peça.
Exija emissão zero nos cenários em que não existe raspagem válida.
O desgaste deve permanecer dentro dos limites definidos e parar de aumentar quando o contato terminar.
13.3. Testes de pintura e materiais
Teste as sete motocicletas com:

* Pintura original.
* Cores claras.
* Cores escuras.
* Cores saturadas.
* Cores neutras.
* Diferentes acabamentos.
* Restauração original.
* Remoção e reinstalação de peças.
* Cancelamento da personalização.
* Reconstrução multiplayer.

Verifique a aparência na oficina, no sol, na sombra, à noite e em movimento.
Inspecione especialmente os materiais vizinhos às regiões pintáveis.
Confirme que a personalização não modifica indevidamente faróis, lanternas, painéis, pneus, bancos e componentes mecânicos.
13.4. Testes de regressão
Execute testes dos sistemas que possam ser afetados pela reforma:

* Grau.
* Quebrão.
* Curvas.
* Frenagem.
* Saltos.
* Lombadas.
* Suspensão.
* Montagem.
* Desmontagem.
* Garupa.
* MOLEJO.
* Animações.
* Câmera.
* Áudio.
* Iluminação.
* Oficina.
* Multiplayer.
* Persistência.

Confirme que as correções não introduziram novos problemas.
13.5. Testes de desempenho
Verifique estabilidade e desempenho com diferentes taxas de quadros, incluindo, quando o ambiente permitir:

* 30 FPS.
* 60 FPS.
* 90 FPS.
* 120 FPS.
* Taxa variável.

Utilize a Unity Profiler e ferramentas adequadas para analisar:

* Custo das consultas físicas.
* Atualização dos pontos de contato.
* Partículas.
* Materiais.
* Draw calls.
* Consumo de memória.
* Alocações recorrentes.
* Instâncias.
* Atualizações de shaders.
* Comportamento com múltiplas motocicletas visíveis.
* Desempenho dos sistemas de oficina e personalização.

Considere cenários representativos de PC e iOS.
Diferencie taxas de quadros simuladas ou limitadas pela bancada de desempenho real medido em hardware.
Se não houver dispositivo iOS ou ambiente multiplayer real disponível, execute as validações locais possíveis e registre claramente as limitações.
Não apresente testes simulados como validações realizadas em dispositivos físicos ou salas reais.
13.6. Compilação e funcionamento
Execute a compilação e os testes da Unity utilizando as ferramentas disponíveis.
Verifique:

* Erros de compilação.
* Exceções.
* Referências ausentes.
* Erros durante Play Mode.
* Problemas de importação.
* Materiais incompatíveis.
* Shaders quebrados.
* Problemas de serialização.

Sempre que possível, execute testes Edit Mode e Play Mode.
Corrija os erros introduzidos pela reforma antes de avançar.
Registre problemas preexistentes separadamente, sem ocultá-los ou atribuí-los incorretamente às novas alterações.
14. AUDITORIA FINAL E CRITÉRIOS DE ACEITAÇÃO
Após concluir as implementações, realize uma auditoria final completa, utilizando prioritariamente o agente principal.
Recorra a subagentes somente quando houver necessidade técnica comprovada.
Não repita investigações completas que já estejam validadas sem existir uma razão técnica.
Revise individualmente as sete motocicletas e todas as variantes relevantes.
A reforma será considerada concluída somente quando os critérios aplicáveis abaixo forem atendidos.
14.1. Oficina

* Peças removíveis funcionando corretamente.
* Peças substituíveis funcionando corretamente.
* Reinstalação sem duplicações.
* Fixações fisicamente coerentes.
* Dependências tratadas.
* Nenhuma peça órfã.
* Nenhuma luz órfã.
* Nenhum collider indevido.
* Nenhum emissor deslocado.
* Nenhuma interpenetração indevida nas configurações validadas.
* Geometria exposta com acabamento correto.
* Prévia funcional.
* Aplicação e cancelamento funcionais.
* Restauração original funcional.

14.2. Escapamentos

* Tubulação contínua.
* Interior modelado.
* Saídas corretamente posicionadas.
* Suportes coerentes.
* Nenhuma interferência indevida com pneus, suspensão ou ocupantes.
* Opção “Só o cano” devidamente implementada nas configurações compatíveis.
* Sons e efeitos correspondentes ao escapamento instalado.

14.3. Faíscas

* Contato físico real.
* Emissão originada no ponto correto.
* Direção coerente.
* Intensidade proporcional.
* Lados independentes.
* Comportamento adequado ao material.
* Emissão zero quando não existe raspagem válida.
* Nenhum efeito persistente após remoção ou troca da peça.

14.4. Desgaste

* Progressivo.
* Localizado.
* Visualmente realista.
* Coerente com o material.
* Persistente conforme as regras implementadas.
* Sem transferência incorreta entre variantes.
* Funcionamento com e sem garupa.
* Integração correta com pintura e reparo, quando aplicável.

14.5. Pinturas e texturas

* Personalização funcional nas sete motocicletas.
* Escolha livre de cores.
* Acabamentos diferenciados.
* Materiais fisicamente coerentes.
* Máscaras adequadas.
* Texturas sem inconsistências relevantes.
* Preservação dos materiais não pintáveis.
* Restauração original.
* Persistência.
* Sincronização multiplayer.

14.6. Integridade geral

* Sistemas alterados compilando corretamente.
* Funcionalidades integradas ao jogo.
* Sistemas existentes preservados.
* Testes de regressão executados.
* Desempenho avaliado nos ambientes disponíveis.
* Nenhuma funcionalidade classificada como validada sem evidência suficiente.

Quando identificar um problema, execute o ciclo:
REPRODUZIR → IDENTIFICAR A CAUSA → CORRIGIR → TESTAR → REVISAR.
Repita esse ciclo conforme necessário até que os critérios correspondentes sejam atendidos ou exista um impedimento concreto e documentado.
Não declare que o projeto está completamente livre de bugs sem evidências.
15. ENTREGA FINAL OBRIGATÓRIA
Entregue todas as implementações diretamente no projeto real do KxMotos.
O resultado deve incluir:

1. Scripts corrigidos e integrados.
2. Prefabs atualizados.
3. Modelos e arquivos de autoria ajustados.
4. Peças e variantes funcionais.
5. Perfis individuais das motocicletas.
6. Montagem modular corrigida.
7. Dependências da oficina corrigidas.
8. Sistema físico de raspagem e faíscas.
9. Sistema progressivo de desgaste.
10. Pinturas e materiais reformulados.
11. Texturas corrigidas.
12. Persistência funcional.
13. Integração multiplayer.
14. Testes automatizados relevantes.
15. Backup das alterações.
16. Evidências visuais.
17. Arquivo de progresso atualizado.

15.1. Evidências
Organize evidências representativas, incluindo:

* Antes e depois dos defeitos de montagem.
* Encaixes corrigidos.
* Frente da Yamaha XJ6F.
* Baús e suportes da Africa Twin.
* Escapamentos e variantes “Só o cano”.
* Raspagem das pedaleiras.
* Raspagem das rabetas.
* Desgaste progressivo.
* Comportamento com garupa.
* Comportamento sem garupa.
* Galeria das sete motocicletas com exemplos de cores e acabamentos.

Utilize capturas ou vídeos curtos quando o ambiente permitir.
Evite produzir centenas de capturas redundantes. Priorize evidências que comprovem efetivamente as implementações.
15.2. Relatório final
Apresente um relatório técnico objetivo contendo:

* O que foi implementado.
* Problemas encontrados.
* Causas confirmadas.
* Arquivos modificados.
* Sistemas corrigidos.
* Matriz por motocicleta e família de peças.
* Variantes e compatibilidades.
* Testes realizados.
* Resultados reais.
* Métricas disponíveis.
* Localização do backup.
* Localização das evidências.
* Pendências e bloqueios reais, caso existam.

Diferencie claramente funcionalidades implementadas, funcionalidades validadas e funcionalidades ainda pendentes.
Não entregue apenas o relatório. A implementação real é a prioridade.
DIRETRIZ FINAL
Trabalhe com autonomia, inteligência, organização e atenção máxima aos detalhes.
Utilize a Unity e o Blender efetivamente quando disponíveis e necessários.
Não desperdice recursos criando dezenas de agentes, repetindo análises ou produzindo documentação desnecessária.
Priorize concluir integralmente o máximo de funcionalidades previstas, mantendo o projeto consistente e preservando os sistemas existentes.
Quero motocicletas com montagem extremamente realista, peças devidamente encaixadas, personalizações completas, faíscas originadas nos pontos físicos corretos, desgaste convincente, pinturas de alta qualidade e funcionamento consistente durante a pilotagem.
Nenhuma peça deve permanecer flutuando, duplicada, atravessando outra peça ou emitindo efeitos de uma posição incorreta nas configurações validadas.
Todas as correções devem respeitar as particularidades de cada uma das sete motocicletas.
Comece imediatamente pela auditoria inicial e pelo ponto de recuperação. Em seguida, execute as etapas estabelecidas, implementando, testando e corrigindo continuamente, sem solicitar confirmações desnecessárias.
A missão é entregar uma reforma funcional, profissional, realista, eficiente e devidamente integrada ao KxMotos.
