# Revisão de realismo, contatos e áudio

Escopo autorizado pelo pedido detalhado: corrigir chiado, interior dos escapes, pés/pose do piloto e garupa em todas as montagens compatíveis; revisar câmera e movimentação manual para trás. Preservar desempenho do turbo, removendo seus sons. O usuário já dispensou o teste físico de iOS; a compilação C# permanece viável.

## Decisões de implementação

Áudio: medir separadamente carga e corte, com originais e canos. A síntese atual soma ruído branco em cada explosão e um sinal de admissão forte/contínuo. Corrigir a geração e a banda dessas fontes, mantendo a cadência por cilindros e os estalos Athlon. Não importar gravações sem licença nem alegar fidelidade acústica medida. Reexecutar a matriz completa de transmissão/perfis e registrar antes/depois do ruído.

Geometria: corrigir no Blender o winding após reflexão de eixos e a continuidade entre lábio chanfrado e parede interna. Duto completo em todos os LODs. Cano direto conserva abertura; silenciadores possuem defletor interno. Criar internos específicos para os seis originais, dimensionados a partir dos pontos documentados no projeto. Acabamento pertence à malha original/peça instalada, acompanhando sua articulação. Remover o cone provisório de ExhaustFx depois da instalação dos assets definitivos.

Pés: calibrar a sola e orientação no calçado real do esqueleto; os valores antigos somavam offsets fixos ao tornozelo. A sola deve apoiar na pedaleira/plataforma, com configuração individual por moto. A autoria no editor calcula ângulos do pé com todos os vértices do calçado contra o escape instalado e os extremos de suspensão. O player lê exclusivamente as poses salvas por moto/escape; não busca triângulos durante a personalização. Quatro contatos individuais preservam as alturas distintas das pedaleiras esquerda/direita. Apoios ausentes e o piso aberto da PCX recebem geometria de suporte com três LODs, fixada ao chassi. O apoio só pode deslizar 2 cm ao longo da pedaleira. Nenhuma pose escondida, translação livre ou peça atravessando o apoio é aprovada. Configurações sem solução exigem correção da autoria ou rejeição no catálogo. Posição de quadril/mãos continua por moto e usa IK existente. Validar com bake do esqueleto, proximidade da malha e capturas; limites de amostragem não constituem detector universal de interseções.

Ré manual: antecipar apoio dos pés durante a espera do comando, limitar força/velocidade pelo peso e aplicar gravidade real da rampa. Soltar os pés da pedaleira, alternar passos em função de distância, fixar apoio no mundo, limpar plantas ao iniciar nova manobra, transições suaves e olhar para trás conforme direção. Não permitir apoio fictício no ar/grau/queda. Replicar intenção/fase no RiderNet, preservando o formato do pacote.

Câmera: preservar as correções recentes, reexecutar foco/UI/pinça, salto, pouso e ângulos por moto. Investigar qualquer nova falha reproduzida sem introduzir amortecimento que restaure os balanços removidos.

## Validação e limites

Usar cópia isolada para Unity/Blender e perfis, sem fechar o editor do usuário. Matriz de todas as alternativas individuais e pares de acessórios com interferência relevante, todos os perfis sonoros/marchas e piloto/garupa. Produto cartesiano de todas as categorias é registrado à parte, sem chamar testes individuais de exaustão combinatória. Testar ré, reentrada, apoio e rede com objetos reais; repetir regressões e gerar Windows. Compilação iOS não equivale a teste no aparelho. Não declarar escuta humana, teste nativo de Alt+Tab ou qualquer execução que não tenha ocorrido. Relatório final contém problemas encontrados, corrigidos e pendências efetivas.
