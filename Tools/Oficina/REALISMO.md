# Autoria e validação de contatos/escapamentos

Execute em uma cópia isolada do projeto, Unity 6000.6.12f1 e Blender 5.3. Nunca abra duas instâncias no mesmo projeto. Os helpers C# de Tools/Oficina são copiados para Assets/KxMotos/Scripts da cópia de QA; os de Regressoes, para Editor. Os métodos Batch encerram o editor com código de resultado.

Ordem de autoria, apenas quando alterar geometria/configuração:

1. Blender `gerar_escapes_rua.py`, Unity `KxMotos.KxImportarRua.Batch`.
2. Blender `interiores_originais_blender.py`, Unity `KxInstalarRealismo.Batch`.
3. Blender `adaptadores_blender.py`, Unity `KxReposicionarEscapes.Batch`.
4. Para as frentes compactas: `KxFrentesBlender.Exportar`, Blender `frentes_blender.py`, `KxFrentesBlender.Importar`. O marcador `_parede2mm` e `tratadas.json` evitam solidificação repetida. A entrada histórica versão 1 usa a migração; a versão 2 preserva a junção inferior.
5. Blender `suportes_pes_blender.py`, Unity `KxInstalarApoios.Batch`. Apoios pertencem ao chassi, independentemente do escape.
6. Unity `KxTestePesCompleto.Batch -calibrarPes`: usa a sola real e todos os vértices do calçado Mozo_x, gera poses por escape e `Resources/Piloto/contatos_mozo.json`. Perfis existentes e GUIDs são atualizados; não recrie as metas.
7. Unity `KxTestePesCompleto.Batch` sem o argumento: testa exclusivamente o caminho de leitura usado pelo player. Nove estados por escape (incluindo yaw global ±90°), piloto e garupa. A geometria é exportada para `Logs/realismo/matriz_pes`.
8. Blender `--background --python Tools/Oficina/validar_matriz_pes_blender.py -- CAMINHO_DA_QA/Logs/realismo/matriz_pes`; exige distância mínima de 3 mm e nenhum vértice próximo no lado interno da malha do escape. Essa amostragem não prova a ausência de toda interseção possível entre triângulos.
9. Unity `KxAuditarSuportes.Batch`, Blender `--background --python Tools/Oficina/verificar_suportes_blender.py -- CAMINHO_DA_QA/Logs/realismo/suportes`; confere superfície real sob os 24 contatos, tolerância de 8 mm.
10. `Validar-Oficina.ps1` executa a estrutura, montagem, gameplay, áudio, câmera, ré e regressões. O alvo iOS verifica apenas compilação C#. Rede, persistência entre processos e callback de áudio no player são etapas separadas.

`KxTesteRedeOficina.Build` produz o player de desenvolvimento. `-testeRealismo` executa pés, mãos da garupa e callback real de áudio em 48 kHz, grava WAVs e capturas. `-testeOficinaRede`, `-hostOficina` e `-tardioOficina` exercitam três processos localhost. `-persistenciaOficina` grava seis motos; adicionar `-lerOficina` em novo processo verifica a restauração.

O player de distribuição não faz busca geométrica nem leitura de bone weights. Lê poses e medidas assadas; avatar novo exige nova autoria/validação. Substituições devem manter os identificadores do catálogo e compatibilidade por chassi. Não considerar a ausência de exceção uma aprovação visual, sonora humana ou de uso comercial dos modelos base.
