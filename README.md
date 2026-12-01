# Quebra-cabeça IoT: laboratório virtual de sinaleiro com ESP32

Laboratório 3D interativo que roda no navegador (Unity WebGL). O usuário monta, peça por peça, o circuito de um sinaleiro controlado por um ESP32, valida a montagem e executa a simulação dos LEDs. O projeto ensina conceitos básicos de eletrônica, protoboard, ESP32 e Internet das Coisas.

Todos os componentes são gerados por código (geometria 3D procedural). O projeto não usa modelos importados nem texturas.

## O que dá para fazer

- Pegar, mover e girar componentes sobre a bancada: ESP32, protoboard, três LEDs, três resistores, cabos jumper e a estrutura do sinaleiro.
- Encaixar peças nos locais corretos. Guias coloridas mostram onde a peça cabe (azul), se ela serve (verde) ou não serve (vermelho).
- Ligar cabos entre pinos do ESP32, furos da protoboard e terminais dos componentes.
- Validar a montagem. O sistema aponta o que está errado, em português, por exemplo LED ausente, polaridade invertida, GND desconectado ou curto-circuito.
- Executar a simulação do sinaleiro, liberada só depois de uma validação bem-sucedida.
- Consultar a ajuda passo a passo, que destaca em 3D as peças e os locais da etapa atual. A ajuda orienta, mas nunca monta o circuito por você.

## Circuito proposto

| Pino do ESP32 | Liga em |
|---|---|
| GPIO 25 | Resistor de 220 Ω do LED vermelho |
| GPIO 26 | Resistor de 220 Ω do LED amarelo |
| GPIO 27 | Resistor de 220 Ω do LED verde |
| GND | Retorno comum dos LEDs, pela protoboard |

Sequência da simulação, repetida até o usuário parar: vermelho por 5 s, verde por 5 s, amarelo por 2 s. A simulação é lógica e não calcula grandezas elétricas.

## Controles

| Ação | Controle |
|---|---|
| Andar | `W` `A` `S` `D` ou setas |
| Subir e descer | `E` e `Q` |
| Correr | `Shift` |
| Olhar ao redor | Segurar o botão direito do mouse e mover |
| Pegar um objeto | Botão esquerdo do mouse, mantido pressionado |
| Soltar e encaixar | Soltar o botão esquerdo |
| Girar o objeto segurado | Roda do mouse (15° por clique) ou `R` (45°, com `Shift` gira ao contrário) |

Botões na tela: **Validar montagem**, **Ajuda** e **Executar simulação** (vira **Parar simulação** enquanto roda).

## Requisitos

- Unity **6000.6.8f1**, a versão fixada em `quebra cabeca iot/ProjectSettings/ProjectVersion.txt`. Instale o módulo **WebGL Build Support** pelo Unity Hub.
- Para jogar a build, um navegador moderno e um servidor HTTP local. Abrir o `index.html` direto do disco (`file://`) não funciona com WebGL.

Os pacotes (URP, Input System, uGUI) são instalados pelo Unity a partir de `Packages/manifest.json`.

## Como executar

### No Editor do Unity

1. No Unity Hub, adicione a pasta `quebra cabeca iot/` e abra com a versão 6000.6.8f1.
2. Abra a cena `Assets/Scenes/SampleScene.unity`.
3. Clique em **Play**.

### Build para o navegador

Pelo menu do Editor: **IoT Lab > Build WebGL**.

Ou pela linha de comando, a partir da pasta do projeto:

```powershell
Unity -batchmode -quit -projectPath "quebra cabeca iot" -executeMethod IoTLab.Editor.WebGLBuilder.Build
```

A saída vai para `quebra cabeca iot/Build/WebGL`, pasta ignorada pelo Git. A build sai sem compressão, então qualquer servidor estático serve os arquivos. Exemplo:

```powershell
cd "quebra cabeca iot/Build/WebGL"
python -m http.server 8080
```

Depois abra `http://localhost:8080` no navegador.

### Testes

No Editor, abra **Window > General > Test Runner**. O projeto tem 204 testes de EditMode e 4 de PlayMode (`Assets/Tests/`).

## Estrutura do projeto

```
quebra cabeca iot/
  Assets/
    Scripts/
      Circuit/          Estado lógico da montagem e validação
      Components/       Componentes interativos, encaixes, cabos e pontos de conexão
      Environment/      Sala, bancada, decoração e iluminação
      Help/             Etapas da ajuda e destaques 3D
      Interaction/      Câmera, entrada (mouse e teclado), seleção por raio, movimento e rotação
      ProceduralModels/ Geração dos modelos 3D e dos materiais
      Simulation/       Controle dos LEDs e do sinaleiro
      UI/               Interface na tela, painel de ajuda e progresso
    Editor/             Build WebGL e ferramentas que só existem no Editor
    Tests/              Testes de EditMode e PlayMode
    WebGLTemplates/     Página HTML da build
  docs.md               Especificação do projeto
```

Cada pasta de `Scripts/` tem uma responsabilidade própria, e o código de jogo lê a entrada só por interfaces (`ILabInput` e `IPointerInput`), sem depender do teclado ou do mouse.

## Limitações conhecidas

- **Reiniciar a montagem** ainda não tem botão. A lógica de apoio existe, mas a funcionalidade está incompleta.
- **Não há RA nem RV com headset.** O projeto é um ambiente 3D em primeira pessoa para mouse e teclado. A entrada foi isolada para facilitar uma adaptação futura, mas a interface na tela e a seleção por raio ainda dependem de uma tela. Suporte a WebXR exigiria avaliação à parte.
- A build WebGL e os testes ainda não têm registro de execução no repositório.

## Documentação

- [`quebra cabeca iot/docs.md`](quebra%20cabeca%20iot/docs.md): especificação completa do projeto.
- [`DOCUMENTACAO_TECNICA_RA_RV_E_CONFORMIDADE.md`](DOCUMENTACAO_TECNICA_RA_RV_E_CONFORMIDADE.md): mapeamento das técnicas de RA/RV e registro de conformidade e segurança.
