# Veículos e ocupantes do Projeto Grau 2

Origem local autorizada em `C:/Users/kx/Desktop/ProjetoGrau2_APK/extraido/ExportedProject`. O importador `Tools/ImportarMapaPG2/veiculos.py` recebe a raiz da exportação e a raiz Unity de destino. Ele mantém o mapa e a exportação de origem, isola os GUIDs e troca as aproximações de shader da exportação pelo URP Lit do projeto.

## Integração no jogo

- ZJ6 no ID 0, S1000RR no ID 5 e Africa Twin no ID 7. O MotocaLoko é o personagem de piloto local, piloto remoto e garupa nas sete motos jogáveis, incluindo a CB500X, a Twister 300, a Brutale e a Streetfighter.
- A pose de vínculo dos 100 ossos do MotocaLoko foi restaurada na bancada Blender. Após reimportar o prefab da exportação, execute `ArtSources/KxBlender/restaurar_bind_motocaloko.py` no Blender em modo background, passando a raiz Unity depois de `--`.
- O MotocaLoko tem medição própria da sola, orientação da palma e folga dos dedos. Os bancos da CB500X, da Twister 300, da Brutale e da Streetfighter têm ajuste de pelve para esse personagem.
- Para MotocaLoko, os nove clipes humanoides de locomoção da pasta fornecida são priorizados. Pilotagem, grau, apoio no solo e transições montadas continuam no controlador do KxMotos, com os encaixes individuais medidos no Blender.
- Os modelos usam a direção, as rodas, os manetes e os pedais separados. Na ZJ6 e na Africa Twin, os pares de retrovisores do prefab entram na oficina. As escolhas da oficina e as pinturas dessas importações têm chaves próprias.
- O menu Unity **KxMotos → Projeto Grau 2 → Auditar prefabs importados** verifica os eixos, a orientação dos pontos, as malhas, os materiais e as matrizes de vínculo dos ossos. A bancada Blender contém instantâneos das sete motos.

## Verificação

- A auditoria em lote da Unity 6000.6.12f1 aprovou a estrutura de 12 motos articuladas, da Twiter estática e do MotocaLoko.
- A bancada em `ArtSources/PG2_Conferencia.blend` é uma inspeção sólida para conferir a geometria e os contatos. Os planos de transparência das rodas da ZJ6 e da S1000RR foram omitidos nessa cópia de inspeção.
- A matriz de Play Mode fica em `E:/KxMotos-PG2-Integracao/motocaloko-contatos-finais/matriz.csv`. O teste exige o MotocaLoko nos dois ocupantes. Os controles de posição e flexão passaram nas 948 amostras, incluindo 97 trocas de peças. A geometria das duas mãos ficou próxima ao contorno das manoplas na inspeção de rodagem das sete motos. Os 18 testes de pacotes conferem a serialização.
- A contagem global inclui três falhas do vínculo da malha móvel do acelerador nos guidões importados. Não houve reprovação de membros na Streetfighter com o MotocaLoko.

## Biblioteca e pendências

- IBEX450, MSV4, MT07, R1250, SA300, Tiger, Titan, Titan2025 e XRE estão no catálogo de assets. Falta calibrar física, oficina e garupa para uso no jogo.
- Twiter foi importada como malha única. Ainda requer separar rodas e direção, criar pivôs e medir os contatos.
- A exportação não contém os controladores de pilotagem em C# utilizáveis pelo Unity. A integração executa o sistema do KxMotos. O giro do punho está ativo, mas a borracha/modelo do acelerador ainda está fundida à malha do guidão.
- As variantes antigas da oficina que dependem da geometria anterior precisam de novos encaixes. Os modelos e dados originais foram preservados. CG 125 e PCX ficaram fora da substituição.
