# Anatomia do piloto e do garupa

## Escopo e fontes

Sete motos selecionáveis no catálogo. O avatar de piloto e de garupa é o Mozo_x. Os pontos originais de banco, guidão e pedaleiras vêm de `MotoModelos`, `MotoNovas` e dos perfis da oficina. Os ajustes de autoria ficam no perfil da própria moto. Marcadores de uma peça instalada têm precedência sobre os pontos originais.

O FBX original tem 68 ossos, incluindo os 52 usados neste trabalho. A auditoria do Blender encontrou zero vértices sem peso nos nove objetos de malha. `auditar_rig_piloto.py` mede a pele das pontas das dez falanges distais e gera `falanges_mozo.json`. O solver usa essas proporções na busca da posição dos dedos.

Os 14 manetes e sete aceleradores usam ilhas separadas no Blender. O Unity encontra essas ilhas nas malhas nativas de cada moto, preserva UV e materiais e cria um pivô para cada componente. A posição do dedo lê o mesmo pivô usado pela peça. `manetes.json` guarda amostras das ilhas, os eixos das manoplas e os pontos da superfície que o solver usa. Os pedais recebem movimento no tornozelo, com a sola mantendo seu ponto de apoio.

O garupa reage a frenagem, aceleração, pouso e inclinação usando o estado da moto que transporta os dois ocupantes. O IK dos pés usa os apoios já calibrados por escape. A pose tenta afastar os joelhos e as canelas da perna do piloto mantendo a mesma posição dos pés. O tráfego de estado acrescenta freios, embreagem, comando de peso, câmbio e ângulo visual do guidão. O índice da moto usa quatro bits.

## Reprodução

Na Unity 6000.6.12f1, rode `KxMotos.EditorTools.KxTesteErgonomia.Batch` numa cópia isolada do projeto, em batchmode. O CSV e os OBJ avaliados vão para `Logs/Ergonomia`. Os OBJ registram a malha realmente deformada pela Unity.

Use `inspecionar_ocupantes.py` no Blender 5.3 para renderizar as vistas e `auditar_intersecoes_ocupantes.py` para contar cruzamentos entre os ocupantes. `particionar_manetes.py` e `medir_acelerador.py` usam os OBJ neutros exportados pela Unity. Para reautorizar máscaras e nomes, exporte a montagem original antes de aplicar o skinning dos comandos no Unity. A pasta `ArtSources/KxBlender/Anatomia` guarda as partições editáveis e a cena de inspeção da Ducati.

Na Scene View, selecione a moto em execução e use o componente **Moto Ergonomia**. O ponto selecionado pode ser enquadrado ou deslocado. O perfil salvo fica em `Resources/Pecas/Perfis`. Para uma peça nova com contato próprio, adicione **Contato ergonômico** ao prefab em seu referencial móvel.

## Validação e retomada

- A cópia isolada está em `%TEMP%/KxMotos-Anatomia-QA`. Os arquivos `Logs/matriz_*.log` registram as diferentes iterações. As malhas da última execução ficam em `Logs/Ergonomia`.
- A primeira matriz completa encontrou 13 falhas de alcance ou apoio. O passe seguinte corrigiu as 13. O ensaio é de distâncias do solver e flexões, com tolerância de 25 mm no pulso e de 15 mm no tornozelo.
- A verificação independente de triângulos encontrou sobreposição entre os dois ocupantes mesmo nos casos em que o IK atingiu o ponto. O controle dos joelhos reduziu os cruzamentos envolvendo a calça do garupa em cerca de 87% nas 28 poses amostradas. Persistem cruzamentos localizados em roupas e calçados. Na próxima autoria, começar pelo pé do garupa em relação à panturrilha do piloto na S1000 RR e na Brutale.
- O teste local em dois editores confirmou a Ducati de índice 8, a garupa no host, o esterço, grau, quebrão, freios, embreagem, acelerador e a troca de escape durante a sessão.
- A Ducati recebeu um assento traseiro autorado no Blender. Na primeira verificação os quatro apoios foram medidos diretamente contra a malha. Os ajustes seguintes de quadril e coluna ainda exigem validação da garupa, em especial o alcance da cintura e o apoio das mãos quando o piloto desmonta.
- A bancada manual é `Ducati_Maos_Corrigida.blend`. A primeira cena deformava a pele na conversão da pose FBX. A bancada usa a malha de frenagem avaliada e os pesos exportados pela Unity, com os ossos recriados na pose de partida. O ensaio conferiu sete malhas sem desvio inicial e resposta localizada ao girar o indicador. Para reproduzir, rode a matriz em uma cópia de QA com `-kxMotoErgonomia 8 -kxBancadaMaos` e passe o OBJ de frenagem e o destino `.blend` para `abrir_maos_ducati.py`.
