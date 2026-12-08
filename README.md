# Quebra-cabeça IoT: laboratório virtual de sinaleiro com ESP32

Laboratório 3D interativo em que o usuário monta, peça por peça, o circuito de um sinaleiro controlado por um ESP32, **programa a placa num computador da sala**, valida a montagem e executa a simulação dos LEDs. O projeto ensina conceitos básicos de eletrônica, protoboard, ESP32 e Internet das Coisas.

Roda de duas formas, com o mesmo código:

- **Meta Quest 3**, em realidade virtual, com os controles Touch (esta branch).
- **Editor do Unity**, com o Quest ligado pelo Quest Link, ou **sem headset**, no VR simulado (veja abaixo).
- **Tela de computador**, no navegador (WebGL), com mouse e teclado.

Todos os componentes são gerados por código (geometria 3D procedural). O projeto não usa modelos importados nem texturas.

## O que dá para fazer

- Pegar, mover e girar componentes sobre a bancada: ESP32, protoboard, três LEDs, três resistores, cabos jumper e a estrutura do sinaleiro.
- Encaixar peças nos locais corretos. Guias coloridas mostram onde a peça cabe (azul), se ela serve (verde) ou não serve (vermelho).
- Ligar os cabos entre os pinos do ESP32, os furos da protoboard e os terminais do sinaleiro. **A cor do cabo é a cor do LED que ele aciona**, a mesma do disco do pino no ESP32 e do terminal no sinaleiro.
- **Programar o ESP32 no computador da sala**: escrever o programa em linguagem Arduino (`pinMode`, `digitalWrite`, `delay`), verificar, ler as explicações de cada linha e enviar para a placa. Veja o [guia de programação](GUIA_PROGRAMACAO_ESP32.md).
- Validar a montagem. O sistema aponta o que está errado, em português, por exemplo LED ausente, polaridade invertida, GND desconectado ou curto-circuito.
- Executar a simulação. Ela só é liberada com o circuito validado **e** um programa na placa, e os LEDs seguem o programa que você escreveu.
- Consultar a ajuda passo a passo, que destaca em 3D as peças, os locais e o computador. A ajuda orienta, mas nunca faz o trabalho por você.

## Circuito

| Pino do ESP32 | Cabo | Liga em |
|---|---|---|
| GPIO 25 | vermelho | Resistor de 220 Ω do LED vermelho |
| GPIO 26 | amarelo | Resistor de 220 Ω do LED amarelo |
| GPIO 27 | verde | Resistor de 220 Ω do LED verde |
| GND | 2 cabos pretos | Retorno comum dos LEDs, pela protoboard |

O exemplo do computador reproduz a sequência da especificação: vermelho por 5 s, verde por 5 s, amarelo por 2 s. A simulação é lógica e não calcula grandezas elétricas.

## Controles e comandos

### Meta Quest 3

| Controle | O que faz | Detalhes |
|---|---|---|
| **Raio do controle direito** | Aponta | O raio azul sai do controle e mostra um ponto onde bate. |
| **Gatilho direito** | Pega, solta e aperta botões | Segure para carregar uma peça ou a ponta de um cabo e solte para encaixar. Sobre um painel, um toque aperta o botão. |
| **`A` e `B`** (controle direito) | Giram a peça que está na mão | `A` gira 45° para um lado e `B` 45° para o outro. Só funcionam enquanto você segura uma peça. Um LED girado meia-volta troca a polaridade. |
| **Analógico esquerdo para a frente** | **Teleporte** | Veja o passo a passo abaixo. |
| **Analógico esquerdo** (só no modo Contínuo) | Anda | Vai na direção em que a cabeça olha. No modo Teleporte ele não anda. |
| **Analógico direito, para os lados** | Vira a visão | Giro em passos de 30°. Empurre de novo para virar mais. |
| **`Y`** (controle esquerdo) | Traz o painel de montagem | Põe o painel na sua frente, um pouco abaixo dos olhos. Se ele estava escondido, também o mostra. |
| **`X`** (controle esquerdo) | Esconde ou mostra o painel de montagem | Um painel escondido não bloqueia a visão nem o raio. |
| **Botão lateral direito** (aperto, com o dedo do meio) | Pega o painel de montagem e o move | Aponte o raio para o painel, **segure** o botão lateral e mova o controle: o painel acompanha o raio e fica sempre de frente para você. Solte e ele fica onde está. Com o botão apertado, o analógico direito para a frente afasta o painel e para trás aproxima. |
| **Gatilho direito** em uma parte do painel que não é botão | Também move o painel | Funciona como o botão lateral. Em cima de um botão, o gatilho continua apertando o botão. |

Não têm função: o gatilho esquerdo, os botões de aperto (grip), os cliques dos analógicos e o botão Menu. O botão Meta (o do sistema) continua abrindo o menu do Quest.

#### O botão do teleporte

O teleporte **não é um botão**: é o **analógico esquerdo empurrado para a frente**.

1. **Mire.** Empurre o analógico esquerdo para a frente, passando de uns 70% do curso. Um arco sai do controle esquerdo e um anel aparece no chão.
2. **Escolha o lugar.** Mova o controle esquerdo. O anel **verde** mostra que dá para ficar em pé ali. O anel **vermelho** mostra que não dá (dentro da bancada, de um móvel ou fora da sala).
3. **Vá.** Solte o analógico, deixando-o voltar para menos de 30% do curso. Você aparece no anel, com a mesma altura de cabeça e olhando para o mesmo lado. Se o anel estava vermelho, nada acontece.

Se o analógico esquerdo estiver andando em vez de teleportar, o modo está em **Contínuo**. Toque em **Teleporte / Contínuo** no topo do painel de montagem para voltar ao teleporte.

O teleporte é o padrão porque é o jeito de se mover que a Meta recomenda: não precisa de espaço para andar e não causa enjoo. Você já começa na frente da bancada, ao alcance dela.

#### Botões do painel de montagem

O painel flutua ao lado da bancada. Aponte com o raio e aperte o gatilho direito. Para mudar o painel de lugar, aponte para ele e segure o botão lateral do controle direito.

| Botão | O que faz |
|---|---|
| **Bancada** | Leva você para a frente da bancada, de frente para ela. O painel vai junto e fica à esquerda da vista (40°). |
| **Computador** | Leva você para a frente da tela do computador, de frente para ela. O painel vai junto e fica bem mais à esquerda (75°), para não cobrir a tela. |
| **Teleporte / Contínuo** | Troca o jeito de andar. O texto do botão mostra o modo atual. |
| **Em pé / Sentado** | Ajusta a altura dos olhos. **Sentado** levanta você até 1,45 m, para a bancada ficar na altura certa. |
| **Validar montagem** | Confere o circuito e lista os problemas, em português. |
| **Ajuda** | Abre a ajuda passo a passo. Dentro dela: **< Anterior**, **Próxima >** e **Fechar**. |
| **Executar simulação / Parar simulação** | Liga o sinaleiro com o programa que está na placa. Fica apagado até a montagem ser validada e a placa ter um programa. |

#### Computador de programação

A tela fica na mesa do fundo, na parede da direita (toque em **Computador** para ir até lá). Aponte para uma linha do programa e aperte o gatilho para selecioná-la. O guia completo está em [`GUIA_PROGRAMACAO_ESP32.md`](GUIA_PROGRAMACAO_ESP32.md).

| Botão | O que faz |
|---|---|
| **Pino - / Pino +** | Troca o número do pino da linha selecionada (2, 4, 25, 26, 27, 32, 33). |
| **IN/OUT** ou **HIGH/LOW** | Em `pinMode`, alterna entre INPUT e OUTPUT. Em `digitalWrite`, alterna entre HIGH e LOW. |
| **Tempo - / Tempo +** | Muda o `delay` de 0,5 em 0,5 segundo, de 0,5 s a 10 s. |
| **Subir / Descer / Apagar** | Move ou remove a linha selecionada. |
| **+ pinMode / + digitalWrite / + delay** | Acrescenta uma linha depois da selecionada. |
| **Verificar** | Confere o programa, explica os erros e mostra o que os LEDs vão fazer. |
| **Enviar para o ESP32** | Guarda o programa na placa. A placa precisa estar na bancada. |
| **Carregar exemplo / Limpar / Apagar placa** | Carrega o sinaleiro de exemplo, esvazia o texto ou apaga o programa da placa. |

#### Montar o circuito

| Ação | Como fazer |
|---|---|
| Pegar uma peça | Aponte para ela (ela ganha um destaque) e segure o gatilho direito. |
| Encaixar | Leve a peça até o local indicado. A guia **azul** mostra onde cabe, a **verde** que serve e a **vermelha** que não serve. Solte o gatilho. |
| Ligar um cabo | Pegue a **ponta** do cabo, leve até um pino, um terminal ou um furo da protoboard (um marcador verde ou vermelho aparece) e solte. |
| Desligar um cabo | Pegue a ponta que está ligada: ao puxá-la, a ligação é desfeita. |
| Mão firme | O pino escolhido fica segurado. O marcador só passa para o pino vizinho depois que o raio fica uns 0,25 s em cima dele. Isso evita trocar de pino por causa de tremor, e soltar o gatilho liga no pino em que você estava firme. Sair de cima do pino é imediato. O tempo é `CablePlug.SwitchDelaySeconds`, e 0 desliga. |

### VR simulado, no Editor, sem headset

No Play, o laboratório liga o VR simulado depois de 1,5 s sem encontrar um headset. Os dois controles aparecem, o direito aponta para onde o mouse aponta, e o painel VR substitui a interface plana.

| Tecla ou botão | O que faz |
|---|---|
| Mouse | Aponta (controle direito) |
| Botão esquerdo do mouse | Pega, solta e aperta botões (gatilho) |
| `R` (`Shift` + `R` para o outro lado) | Gira a peça (`A` e `B`) |
| `W` `A` `S` `D` ou setas, `Q` `E`, `Shift` | Andam, descem e sobem, correm |
| Botão direito do mouse, com o mouse | Olha ao redor |
| `Y` | Traz o painel de montagem para perto |
| `H` | Esconde ou mostra o painel de montagem |
| Botão do meio do mouse sobre o painel | Pega o painel de montagem e o move (o botão esquerdo também, fora dos botões) |
| **Bancada** e **Computador** (no painel) | Levam a câmera até lá |
| `F2` | Volta para a tela comum e liga o VR simulado de novo |

O VR simulado não tem teleporte nem a postura sentado, porque eles dependem dos controles reais.

### Tela de computador (mouse e teclado)

| Ação | Controle |
|---|---|
| Andar | `W` `A` `S` `D` ou setas |
| Descer e subir | `Q` e `E` |
| Correr | `Shift` |
| Olhar ao redor | Segurar o botão direito do mouse e mover |
| Pegar, soltar e clicar | Botão esquerdo do mouse |
| Girar a peça segurada | Roda do mouse (15°) ou `R` (45°, com `Shift` ao contrário) |

No Editor, o botão **Play** liga o VR simulado. Use `F2` para ver a tela comum, que é a que roda no navegador (WebGL).
## Gerar o APK para o Quest 3 (GitHub Actions)

O APK é gerado na nuvem pelo workflow [`build-quest-apk.yml`](.github/workflows/build-quest-apk.yml). Não precisa do módulo Android do Unity na sua máquina.

**Uma vez só**, em *Settings > Secrets and variables > Actions > New repository secret*, crie:

| Secret | Conteúdo |
|---|---|
| `UNITY_LICENSE` | O texto do arquivo `.ulf` da licença Unity Personal. Veja [como obter](https://game.ci/docs/github/activation). |
| `UNITY_EMAIL` | O e-mail da conta Unity. |
| `UNITY_PASSWORD` | A senha da conta Unity. |

Não existe `UNITY_SERIAL` para a licença Personal. O GameCI lê o serial de dentro do `.ulf` (da linha `<DeveloperData Value="...">`) e usa junto com o e-mail e a senha. O workflow confere isso antes de começar e avisa se o `UNITY_LICENSE` não tem essa linha.

Se a ativação falhar mesmo com os três secrets:

- **O `.ulf` precisa ser o arquivo completo**, de `<?xml` até `</root>`, de `C:\ProgramData\Unity\Unity_lic.ulf`. Em algumas versões do Unity Hub esse arquivo não é criado, e o GameCI documenta um caminho alternativo por ativação manual.
- **E-mail e senha precisam ser de uma conta com login direto no Unity.** Contas que entram por Google ou com verificação em duas etapas não funcionam pela linha de comando. Crie uma senha própria da conta, em *id.unity.com*.
- **Saia da conta no Unity Hub** depois de copiar o `.ulf`, para não ocupar a vaga da licença Personal.

**Para gerar:** faça push na `feat/to-meta-quest` ou na `main`, ou rode o workflow à mão em *Actions > Build APK (Meta Quest 3) > Run workflow*. Quando terminar, abra a execução e baixe o artefato **`iot-lab-quest3-apk`**. Ele fica guardado por 30 dias.

**Instalar no Quest 3:** ative o modo desenvolvedor do headset, descompacte o artefato e, com o headset ligado ao PC:

```powershell
adb install -r iot-lab-quest3.apk
```

Também funciona pelo SideQuest. O app aparece em *Fontes desconhecidas* na biblioteca do headset. O APK sai assinado com a chave de depuração do Unity, o que basta para instalar direto no headset, mas não para publicar na loja da Meta.

## Rodar no Editor do Unity

Requisitos: Unity **6000.6.8f1**, a versão fixada em `quebra cabeca iot/ProjectSettings/ProjectVersion.txt`.

1. No Unity Hub, adicione a pasta `quebra cabeca iot/` e abra com a versão 6000.6.8f1.
2. **Uma vez só**, rode o menu **IoT Lab > Meta Quest 3 > Configure Project**. Ele liga o OpenXR e os controles Touch para o Editor no PC e aplica as configurações do Quest (Android, Vulkan, MSAA).
3. Abra a cena `Assets/Scenes/SampleScene.unity` e clique em **Play**.

O que aparece no Play depende de ter ou não um headset:

| Situação | O que acontece |
|---|---|
| **Quest conectado pelo Quest Link**, com o *Meta Quest Link* como runtime OpenXR ativo | VR de verdade no Editor: seus dois controles aparecem e você anda no laboratório. |
| **Sem headset** | **VR simulado**, ligado sozinho após 1,5 s: os dois controles aparecem, o direito segue o mouse, e o painel de montagem VR substitui a interface plana. A tecla `F2` volta para a tela comum e liga o VR simulado de novo. |
| Navegador (WebGL) | Tela comum, com mouse e teclado. |

Para usar o Quest Link: abra o app Meta Quest Link no PC, vá em *Configurações > Geral* e marque **Usar o Meta Quest Link como runtime OpenXR ativo**, depois conecte o headset e escolha *Quest Link*. Se o headset não for detectado, o Console do Unity avisa e o Play cai no VR simulado.

No VR simulado, o mouse faz o que o controle direito faz: botão esquerdo pega, solta e aperta botões. `R` gira a peça, `W A S D` e `Q E` andam, o botão direito do mouse com o mouse olha, e `Y` traz o painel para perto. Isso testa o laboratório e os painéis, mas **não testa a leitura dos controles reais**, que só se confere no Quest.

O menu **IoT Lab > Meta Quest 3** também tem **Build APK** (gera o APK local, o que exige o módulo Android Build Support). O mesmo método roda pela linha de comando:

```powershell
Unity -batchmode -quit -projectPath "quebra cabeca iot" -executeMethod IoTLab.Editor.QuestSetup.Build
```
### Versão para navegador

O menu **IoT Lab > Build WebGL** gera a versão para navegador em `quebra cabeca iot/Build/WebGL`. Sirva essa pasta com um servidor HTTP local (`python -m http.server 8080`), porque abrir o `index.html` direto do disco não funciona com WebGL.

## Testes

No Editor, abra **Window > General > Test Runner**. O projeto tem testes de EditMode e de PlayMode em `Assets/Tests/`. Eles cobrem a montagem, a validação, a simulação, o programa do ESP32, o computador, os painéis 3D e o deslocamento em VR.

Ler os controles reais do Quest não é coberto pelos testes. Isso só se confere rodando o app no headset.

## Estrutura do projeto

```
quebra cabeca iot/
  Assets/
    Scripts/
      Circuit/          Estado lógico da montagem e validação
      Components/       Componentes interativos, encaixes, cabos e pontos de conexão
      Environment/      Sala, bancada, computador, decoração e iluminação
      Esp/              Programa do ESP32: linhas, verificador e placa virtual
      Help/             Etapas da ajuda e destaques 3D
      Interaction/      Câmera, entrada (mouse e teclado), seleção por raio, movimento e rotação
      ProceduralModels/ Geração dos modelos 3D e dos materiais
      Simulation/       Controle dos LEDs e do sinaleiro
      UI/               Interface na tela, painel de ajuda e progresso
      UI/World/         Painéis 3D: computador de programação e painel de montagem do VR
      XR/               Quest 3: controles, corpo do usuário no laboratório e deslocamento
      LabBootstrap.cs   Liga o computador e, com um headset ativo, o modo VR
    Editor/             Build WebGL, configuração e build do Quest, ferramentas de Editor
    Tests/              Testes de EditMode e PlayMode
    WebGLTemplates/     Página HTML da build para navegador
  docs.md               Especificação do projeto
.github/workflows/      Geração do APK
```

O código de jogo lê a entrada só por interfaces (`ILabInput`, `IPointerInput` e `IRayProvider`), por isso o mesmo laboratório funciona com mouse e com os controles do Quest.

## Limitações conhecidas

- **Reiniciar a montagem** ainda não tem botão.
- **O app no Quest ainda não foi testado num headset.** O código e os testes automáticos passam, mas a pose do raio, o conforto de movimento e o desempenho precisam ser conferidos no aparelho. Se o raio parecer inclinado, ajuste `XrHand.GripToAimPitchDegrees`.
- **Sem RA.** O projeto é totalmente virtual. Não há câmera do mundo real nem passthrough.
- O programa do ESP32 é uma lista de linhas, sem digitar texto, e tem só três comandos. A placa é simulada: nada é gravado num ESP32 físico.

## Documentação

- [`GUIA_PROGRAMACAO_ESP32.md`](GUIA_PROGRAMACAO_ESP32.md): como programar a placa no computador do laboratório e os conceitos que ele ensina.
- [`quebra cabeca iot/docs.md`](quebra%20cabeca%20iot/docs.md): especificação do projeto.
- [`DOCUMENTACAO_TECNICA_RA_RV_E_CONFORMIDADE.md`](DOCUMENTACAO_TECNICA_RA_RV_E_CONFORMIDADE.md): técnicas de RA/RV e registro de conformidade e segurança.
