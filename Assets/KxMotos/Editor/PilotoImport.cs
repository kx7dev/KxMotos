using UnityEditor;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Importação do piloto (Assets/KxMotos/Resources/Piloto):
    /// sem expressões faciais/animações (deixa leve), mapas de relevo como Normal Map
    /// e máscaras de opacidade (cílios) usando o cinza como transparência.
    /// </summary>
    public class PilotoImport : AssetPostprocessor
    {
        bool IsPiloto => assetPath.Replace('\\', '/').Contains("KxMotos/Resources/Piloto/");
        // animações de captura de movimento (Mixamo etc.) em Resources/Piloto/Animacoes
        bool IsAnim
        {
            get
            {
                string p = assetPath.Replace('\\', '/');
                return p.Contains("KxMotos/Resources/Piloto/Animacoes/") || p.Contains("KxMotos/Resources/Animacoes/");
            }
        }

        // animações baixadas no Mixamo já no próprio personagem (mesmo esqueleto): tocam direto nos ossos (Generic)
        bool IsMixamo
        {
            get
            {
                string p = assetPath.Replace('\\', '/');
                return p.Contains("KxMotos/Resources/Piloto/Mixamo/") || p.Contains("KxMotos/Resources/Piloto/Mixano/");
            }
        }

        public override uint GetVersion() => 6;

        void OnPreprocessModel()
        {
            if (!IsPiloto && !IsAnim) return;
            var mi = (ModelImporter)assetImporter;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            if (IsMixamo)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                // arquivo só com esqueleto tem um nó só ("root"): sem isso o Unity some com ele e os caminhos
                // das curvas ("pelvis/...") não batem com o personagem ("root/pelvis/...")
                mi.preserveHierarchy = true;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;   // o visual vem do personagem original
                return;
            }
            // Humanoid: o personagem recebe animações de qualquer esqueleto humano (retarget)
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = IsAnim;
        }

        void OnPreprocessAnimation()
        {
            if (!IsAnim && !IsMixamo) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            // o Mixamo chama todo clipe de "mixamo.com": usa o nome do arquivo (ex.: "X Bot@Running" -> "Running")
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            int at = file.LastIndexOf('@');
            if (at >= 0) file = file.Substring(at + 1);
            for (int i = 0; i < clips.Length; i++)
                clips[i].name = clips.Length == 1 ? file : file + "_" + i;
            foreach (var c in clips)
            {
                if (IsMixamo) { c.loopTime = true; c.loopPose = false; continue; }   // In Place: ciclo já fecha sozinho
                // ciclo contínuo e no lugar (quem move o personagem é o jogo)
                c.loopTime = true;
                c.loopPose = true;
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }

        // arte do HUD (Resources/HUD): ícones e painéis desenhados em SVG e convertidos em PNG
        bool IsHud => assetPath.Replace('\\', '/').Contains("KxMotos/Resources/HUD/");

        void OnPreprocessTexture()
        {
            if (IsHud)
            {
                var hi = (TextureImporter)assetImporter;
                hi.textureType = TextureImporterType.Sprite;
                hi.spriteImportMode = SpriteImportMode.Single;
                hi.alphaSource = TextureImporterAlphaSource.FromInput;
                hi.alphaIsTransparency = true;
                hi.sRGBTexture = true;
                hi.mipmapEnabled = true;
                hi.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                hi.filterMode = UnityEngine.FilterMode.Trilinear;
                hi.maxTextureSize = 2048;
                hi.textureCompression = TextureImporterCompression.Uncompressed;   // nítido no PC e no iPhone
                return;
            }
            if (!IsPiloto) return;
            var ti = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            ti.maxTextureSize = 2048;
            if (name.EndsWith("_Normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (name.EndsWith("_Opacity"))
            {
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                ti.alphaIsTransparency = true;
            }
        }
    }
}
