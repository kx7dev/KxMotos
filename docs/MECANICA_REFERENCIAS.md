# Referências e calibração de suspensão

Os anos exatos dos seis assets não estão identificados. Cursos abaixo são referências de famílias/gerações, não uma identificação de ano por aparência. Frequências, amortecimento, centro de massa e batentes de direção continuam sendo calibrações da simulação; não foram medidos fisicamente nessas motos.

| Família | Curso dianteiro/traseiro adotado | Referência |
|---|---:|---|
| Yamaha XJ6F | 130/130 mm | [Manual Yamaha](https://www.pecas-yamaha.com/thumbs/y/pdf/pbs1f8199p0p.pdf), exemplar hospedado por distribuidor de peças |
| Honda CG 125 | 115/82 mm | [Manual Honda CG 125 Fan/Cargo 2013](https://www.honda.com.br/pos-venda/motos/sites/customer_service_motos/files/manuais/CG%20125%20Fan%20e%20Cargo%202013.pdf). O asset tem características de geração anterior; não atribuir este ano ao modelo. |
| Honda PCX | 100/100 mm | Calibração do asset com chave presencial e rodas de 14 polegadas. A geração exata permanece não confirmada. O [manual Honda PCX 2016](https://www.honda.com.br/pos-venda/sites/customer_service_motos/files/manuais/PCX%202016.pdf) descreve outra configuração, 100/85 mm e pneus menores; não serve para afirmar equivalência com este asset. |
| Honda CB500X | 150/135 mm | [Ficha oficial Honda 2019](https://hondanews.eu/pt/pt/cars/media/pressreleases/157298/honda-cb500x-2019) |
| Honda CB300F Twister | 130/120 mm | [Manual Honda 2023](https://www.honda.com.br/pos-venda/motos/sites/customer_service_motos/files/manuais/MP%20CB%20300F%20Twister%20ABS-CBS%20%282023%29%20D2203-MAN-1280_WEB.pdf) |
| BMW S1000RR | 120/117 mm | [Ficha oficial BMW 2023](https://support.bmw-motorrad.com/s/article/S-1000-RR-2023-suspension-geometry-XMcNS) |

O pneu traseiro da Twister foi modelado com largura de 150 mm, conforme o manual citado. As larguras PCX 100/120 mm são referência de uma geração moderna para este asset, ainda sem comprovação de ano; registrar como calibração de autoria, não como identificação de fábrica.

## Pose carregada e limites

A geometria de montagem representa a moto com piloto. O sag calculado pelo equilíbrio das molas já consumiu parte do curso. Assim, a compressão adicional disponível é curso total menos sag, e a extensão visual não pode superar o sag. O garfo move ao longo da coluna inclinada, usando a componente vertical desse deslocamento.

Heave e arfagem devem respeitar simultaneamente os limites de ambos os eixos. A correção intersecta os intervalos permitidos para a posição da carroceria; se não houver interseção, reduz a arfagem até os dois cursos serem possíveis. Isso conserva o apoio dos pneus. Durante grau/RL, a roda elevada deixa de ser uma segunda restrição sobre a rotação da moto.

CG 2,7/3,2 Hz e PCX 2,6/2,8 Hz são frequências escolhidas para calibrar o sag e o comportamento com os cursos adotados. Não são frequências medidas nem constantes de mola publicadas pelos fabricantes. A validação de comportamento e geometria permanece registrada separadamente em `AUDITORIA_MOTOS_CONTROLE.md`.
# Três importações adicionais (2019/2023/2021)

- Africa Twin 23YM: [ficha Honda](https://hondanews.eu/eu/en/motorcycles/media/pressreleases/408726/23ym-crf1100l-africa-twin). 1084 cc, 270°, 75 kW@7500, 105 Nm@6250, 229 kg manual, 1575 mm, 230/220 mm, 18.8 L. Relações manual 1.717 × (2.866,1.888,1.480,1.230,1.064,.972) × 2.625 corroboradas pelo [manual Honda](https://webom.hondamotopub.com/webom/HMJ/MLN241/html/JSC002001.html) de edição posterior; continuidade das relações é uma referência, não medição do GLB.
- Ducati MY21: [brochure Ducati](https://downloads.ctfassets.net/x7j9qwvpvr5s/1VZB1aLy0tDbLbFHURTgHm/5596d5850861dc1a55395d78344097bb/Brochure_MY21_Streetfighter_V4_ENG__.pdf). Cópia de referência em docs/referencias, texto extraído por pypdf. 1103 cc, 208 hp@13000, 123 Nm@9500, 199 kg S, 1488 mm, 120/130 mm, 16 L; primária 1.80, marchas 38/14,36/17,33/19,32/21,30/22,30/24, final 42/15.
- MV: [comunicado do fabricante de 2018, re-hospedado](https://cdn.abicart.com/shop/8037/art99/164138099-f1f545-05.11.2018_MV_Agusta_Brutale_1000_Serie_Oro_EN.pdf): 998 cc, 208 hp@13450, 115.5 Nm, 4-1-4. O comunicado menciona 1432 mm, enquanto o manual de manutenção 2019 Oro/RR re-hospedado em ManualsLib descreve 1415 mm; a autoria usa 1415 mm. A divergência não equivale a homologação da escala. Massa carregada, inércia, corte, RPM de lenta, curva entre pontos publicados e escalonamento MV são calibrações do jogo; tabela de dentes MV ainda não confirmada.

