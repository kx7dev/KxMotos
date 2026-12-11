# Reforma da oficina — progresso

Pedido original: `docs/oficina/PROMPT_REFORMA_OFICINA.md`

## Recuperação

- Git: ramo `backup/antes-reforma-oficina-20261210` (árvore inteira, inclusive o que não estava commitado). O ramo atual e o índice não mudaram.
- Cópia de testes: `%TEMP%\KxMotos-Oficina-QA` (preferências isoladas `kx-qa-oficina`). Desenvolver e testar lá, copiar para cá só o que passou. Rodar: `bash rodar.sh KxTesteReforma.Batch <log> -kxModo <modo>`; saída em `Logs/Reforma`.

## Motos ativas

0 XJ6F · 3 CB500X · 4 Twister 300 · 5 S1000RR · 6 Brutale · 7 Africa Twin · 8 Streetfighter V4 S. Desativadas: 1 CG 125, 2 PCX.

## Etapas

| Etapa | Estado |
|---|---|
| 1 Auditoria e backup | VALIDADO |
| 2 Arquitetura de montagem e dependências | VALIDADO na bancada |
| 3 Peças e variantes por moto | VALIDADO na bancada |
| 4 Raspagem e faíscas | VALIDADO na bancada |
| 5 Desgaste da rabeta | VALIDADO na bancada |
| 6 Pinturas, materiais, texturas | VALIDADO na bancada |
| 7 Persistência e multiplayer | Persistência VALIDADA; multiplayer IMPLEMENTADO, AGUARDANDO VALIDAÇÃO em sala real |
| 8 Regressão e desempenho | VALIDADO no PC; iPhone AGUARDANDO VALIDAÇÃO |
| 9 Auditoria final | VALIDADO na bancada |

## Problemas encontrados (antes)

- 73 casos de peça solta no ar (`docs/oficina/evidencias/antes/soltas.txt`): placa, lanterna e alças da Twister; painel e adesivos da CB500X; roda da Africa Twin sem paralama (pinça e ponta do garfo estavam no paralama); tocos de espelho da Ducati.
- XJ6F, S1000RR e Africa Twin vêm do Projeto Grau 2 e não tinham perfil de oficina: sem frente, rabeta, placa nem baús removíveis.
- "Rabeta compacta" e "Frente compacta" não mudavam nada visível; eliminadores ficavam por cima do suporte de fábrica.
- Luz da placa acendia mesmo sem placa.

## Decisões

- `MotoParticao` (Resources/Pecas/Particoes/moto_N): separação assada em malhas, variantes, dependências e apoios, por moto. Vale por cima do perfil antigo, que continua intacto.
- Regras em `Tools/Oficina/Reforma/motos.py`, peças novas em `pecas.py`, variantes e dependências em `opcoes.py`. `testar.py` percorre as combinações fora do jogo. Refazer: bancada `exportar` → `python gerar.py` → copiar `ArtSources/Oficina/Reforma` → bancada `importar`.
- Slots novos no fim do enum: Painel, SetasFrente, SetasTras, Bagagem, Carenagem.

## Arquivos alterados

- Novos: `Scripts/MotoParticao.cs`, `Scripts/MotoRaspagem.cs`, `Editor/KxReformaImportar.cs`, `Editor/KxTesteReforma*.cs`, `Art/OficinaReforma`, `Resources/Pecas/Particoes`, `Resources/Shaders/KxMoto.mat`.
- Mudados: MotoPecasSlots, MotoMontagem, MotoPersonalizacao, ConfiguracaoMoto, KxOnline, KxOnlineOficina, KxIluminacaoMoto, KxPainelOLED, RabetaDesgastavel, TampaRabeta, ScrapeFx, EngineAudio, MotoController, Rider, KxShaders, MotoVisual, KxVisualRuntime, KxGame, Hud, HudMontagem, HudPersonalizacao, HudOficina, HudLocais, HudMolejoPrevia, OficinaPreview e Editor/KxMateriaisBase.
- Autoria: `Tools/Oficina/Reforma`, `ArtSources/Oficina/Reforma`.

## Testes, resultados e limites

Em `docs/oficina/OFICINA_REFORMA.md`. Fotos em `docs/oficina/evidencias/antes` e `depois`.

## Pendências

- Testar no iPhone e em sala online com PCs diferentes.
- Decidir se a inclinação da Africa Twin deve ser limitada com os baús laterais montados.
