# Prompt — corrigir a favela Mineradora (terreno, entrada e partes abertas) e voltar o andar padrão

Copie o bloco abaixo e envie para o Claude que vai fazer o ajuste.

---

Preciso corrigir a favela Mineradora no mapa Projeto Grau 2 do KxMotos (Unity 6000.6.12f1, URP).
Antes de mudar qualquer coisa, leia `docs/FAVELA_MINERADORA.md` e olhe **todos os prints** em
`docs/favela_mineradora_bugs/` (01 a 09). Eles foram tirados no Play Mode, indo da entrada até o alto da favela.

**Onde está cada coisa**
- Cena: `Assets/KxMotos/Maps/ProjetoGrau2/Cena/KxMapa_ProjetoGrau2.unity`, objeto `KxFavela_Mineradora`
  (células do modelo, `KxFavela_Terreno`, `KxFavela_Rampa` e os colisores).
- Assets: `Assets/KxMotos/Maps/Favelas/Mineradora` (modelo `kx_favela_mineradora.fbx`, `terreno.json`, `celulas.json`, `Recortes/`).
- Geração: `Assets/KxMotos/Editor/KxFavelaFerramentas.cs` (método `Batch`, opção `-kxSoMontar`) e
  `Tools/Favela/blender_terreno.py`, `blender_montar.py`, `blender_exportar.py`.
- Teste: `KxTesteFavela.Batch` (percurso da garagem até a quadra, fotos em `Logs/Visual/favela_teste`).
  No Play, F8 leva a moto para a entrada da favela.

**Problemas para corrigir**
1. **A entrada não parece entrada** (prints 01 e 02). O morro/terreno verde passa por cima da rua de acesso
   e esconde a boca da favela. Vista da rua, parece uma parede de grama com casas em cima. Precisa de uma
   entrada clara: a rua do anel viário tem que continuar em asfalto até dentro da favela, em uma rampa contínua,
   sem degrau, com o terreno recortado dos lados (talude ou muro de arrimo) e sem grama sobre a pista.
2. **Morro atravessando estruturas** (prints 03, 05 e 06). O terreno aparece dentro de casas e muros e cobre becos
   que deveriam ser chão. Onde há construção ou beco, o terreno tem que ficar abaixo do piso ou ser recortado.
3. **Restos de morro dentro da favela** (prints 04, 05 e 06). Becos terminam em rampas de grama e há "triângulos"
   de grama entre as casas (07 e 09). Remova o terreno dentro da área construída e deixe o chão da própria favela.
4. **Falta rua na parte de cima** (prints 04, 05 e 08). Os becos de cima acabam em grama ou morro. Ligue a parte
   alta ao resto com rua ou beco pavimentado, continuando os caminhos que já existem.
5. **Fundos e laterais abertos** (prints 05, 08 e 09). Dá para ver o lado de trás das casas sem fechamento, e a
   favela termina "no vazio". Feche com fachadas, muros ou terreno que encoste nas construções, sem buracos
   por onde a câmera ou a moto atravessem.
6. **Quadra bugada** (prints 06 e 09). Em volta da quadra há blocos de concreto e taludes sobrando, como na faixa
   cinza listrada atrás do muro no print 09. A quadra tem que ficar plana, com o entorno limpo e com acesso.

7. **Voltar o andar do personagem ao padrão de antes.** Hoje o andar para frente usa
   `Assets/KxMotos/Resources/PG2Veiculos/Locomocao/Walk.fbx`, que é animação extraída do GTA V
   (ossos `SKEL_*`). Ele não está no Git e não pode entrar no projeto. Volte ao `WalkFwd.anim` da mesma pasta,
   que era o andar padrão (commit 651e1cf):
   - `Assets/KxMotos/Scripts/Rider.cs`, por volta da linha 205: tire a preferência por `clip.name == "Walk"`
     (e o comentário "Prefere o novo Walk.fbx") e deixe todos os clipes de `Locomocao` irem para a lista, como antes.
   - `Assets/KxMotos/Editor/KxMontarAnimatorAPe.cs`, por volta da linha 36: `andar` passa a ser só `Existente("WalkFwd")`,
     sem carregar `Walk.fbx`. Se o Animator a pé já foi gerado com o Walk, gere de novo.
   - Apague `Walk.fbx` e `Walk.fbx.meta` dessa pasta de Resources e confira que nenhum controller, prefab ou cena
     aponta para o GUID `d3f1b6a6d4640a14286d49d1a8d58b74`.
   - Teste no Play: descer da moto e andar para frente, para os lados e para trás, sem pose T nem pé deslizando.

**Regras**
- Mantenha os modelos, materiais e texturas que já estão na pasta da favela. **Não traga de volta** as 31 texturas que
  ficaram em `ArtSources/FavelaTerceiros`: são texturas do GTA V e não entram no projeto. Se precisar de textura
  nova, use CC0 (Poly Haven / ambientCG) e registre em `Assets/KxMotos/CREDITOS.txt`.
- Antes de editar a cena, faça backup dela.
- Prefira corrigir na geração (terreno/recortes em `KxFavelaFerramentas` ou `blender_terreno.py`) a editar à mão.
  Assim a correção não se perde ao regenerar.
- Colisão e visual têm que bater: onde se vê rua, a moto anda; onde se vê parede, ela bate.
- Pense no iPhone: nada de malha ou colisor pesado sem necessidade.

**Como provar que ficou bom**
- Rode `KxTesteFavela.Batch` e confira que a moto vai da garagem até a quadra sem cair nem ser reposicionada.
- Tire prints nos mesmos pontos dos prints 01 a 09 e compare antes e depois. Salve os novos em
  `docs/favela_mineradora_bugs/depois/`.
- Se mudar a forma das ruas, gere o minimapa de novo (`KxMapaProjetoGrau2.SoMinimapa`).
- Ao final, diga o que foi corrigido em cada item de 1 a 7 e o que ficou pendente.
