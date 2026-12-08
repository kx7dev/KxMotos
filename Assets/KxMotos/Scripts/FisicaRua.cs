using UnityEngine;

namespace KxMotos
{
    /// <summary>Mola/amortecedor em unidades SI. Calibrações de jogo ficam na ficha de cada moto.</summary>
    public static class SuspensaoFisica
    {
        public static float Sag(float frequencia) => 9.81f / Mathf.Pow(2f * Mathf.PI * frequencia, 2f);
        /// <param name="precarga">Pré-carga da mola (m de compressão já feita com a suspensão toda estendida).
        /// Com ela o sag fica em ~30 % do curso e a roda estendida ainda é empurrada contra o chão.</param>
        public static float Forca(float compressao, float velocidade, float massaApoiada, float frequencia,
                                  float amortCompressao, float amortRetorno, float curso, float precarga = 0f)
        {
            if (compressao + precarga <= 0f) return 0f;
            float omega = 2f * Mathf.PI * Mathf.Max(0.5f, frequencia);
            float k = massaApoiada * omega * omega;
            float c = 2f * massaApoiada * omega * (velocidade >= 0f ? amortCompressao : amortRetorno);
            float batente = Mathf.Max(0f, (compressao - curso * 0.8f) / Mathf.Max(0.01f, curso * 0.2f));
            // Só a compressão é digressiva; o retorno é linear (é ele que segura a moto depois de um pouso).
            float amort = c * (velocidade >= 0f ? VelocidadeDigressiva(velocidade) : velocidade);
            // Fim de curso hidráulico: nos últimos 30 % o óleo freia a compressão (o pouso não bate seco).
            float fim = Mathf.Clamp01((compressao - curso * 0.7f) / Mathf.Max(0.01f, curso * 0.3f));
            if (velocidade > 0f) amort += 3f * 2f * massaApoiada * omega * velocidade * fim;
            return Mathf.Clamp(k * (compressao + precarga) + amort + k * curso * 0.3f * batente * batente,
                               0f, massaApoiada * 9.81f * 8f);
        }

        // Compressão digressiva: acima de ~0,3 m/s na haste as válvulas de alta velocidade abrem e a força cresce
        // bem menos. Sem isso, a roda subindo a 3 m/s numa lombada virava uma barra rígida e lançava o chassi.
        public const float JoelhoAmortecedor = 0.3f, InclinacaoAltaVelocidade = 0.2f;
        public static float VelocidadeDigressiva(float v)
        {
            float a = Mathf.Abs(v);
            return a <= JoelhoAmortecedor ? v
                : Mathf.Sign(v) * (JoelhoAmortecedor + (a - JoelhoAmortecedor) * InclinacaoAltaVelocidade);
        }

        public static void Mola(ref float x, ref float v, float alvo, float frequencia, float amort, float dt)
        {
            if (dt <= 0f) return;
            float w = 2f * Mathf.PI * frequencia, a = w * amort, d = w * Mathf.Sqrt(1f - amort * amort);
            float e = Mathf.Exp(-a * dt), s = Mathf.Sin(d * dt), c = Mathf.Cos(d * dt), y = x - alvo;
            x = alvo + e * (y * c + (v + a * y) / d * s);
            v = e * (v * c - (w * w * y + a * v) / d * s);
        }
    }

    /// <summary>Progressão do ParaBarroDanificavel.GastarCarenagem, RVA 0x2CC7FE8.</summary>
    public static class DesgasteRua
    {
        public const float MetrosBase = 250f, LentidaoBanco = 3f;
        public static float Avancar(float gasto, float metros)
        {
            gasto = Mathf.Clamp01(gasto);
            if (metros <= 0f || float.IsNaN(metros) || float.IsInfinity(metros)) return gasto;
            return Mathf.Clamp01(gasto + metros / (MetrosBase * Mathf.Lerp(1f, LentidaoBanco, gasto)));
        }
        public static Vector4 Plano(float angulo, Vector3 eixo, float raio)
        {
            float a = angulo * Mathf.Deg2Rad;
            var n = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            return new Vector4(n.x,n.y,n.z,raio-Vector3.Dot(n,eixo));
        }
        public static float Distancia(Vector4 plano, Vector3 p) => plano.x*p.x + plano.y*p.y + plano.z*p.z + plano.w;
        public static float AnguloContato(Vector3 p, Vector3 eixo, float raio, float minimo = 30f, float maximo = 155f)
        {
            float y=p.y-eixo.y,z=p.z-eixo.z,r=Mathf.Sqrt(y*y+z*z);
            if(r<raio || r<0.0001f)return maximo;
            float phi=Mathf.Atan2(z,y), arco=Mathf.Acos(Mathf.Clamp(-raio/r,-1f,1f));
            float melhor=maximo;
            for(int i=0;i<2;i++)
            {
                float a=(phi+(i==0?arco:-arco))*Mathf.Rad2Deg;
                a=Mathf.Repeat(a,360f);
                if(a>=minimo && a<=melhor)melhor=a;
            }
            return melhor;
        }
    }
}
