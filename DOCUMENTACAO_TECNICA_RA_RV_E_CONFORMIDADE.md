# Documento técnico: mapeamento de técnicas de RA/RV e registro de conformidade e segurança

**Projeto:** Laboratório virtual IoT, montagem de sinaleiro com ESP32 (`quebra cabeca iot/`)
**Motor e versão:** Unity 6000.6.8f1, URP 17.6.0, Input System 1.20.1, XR Plugin Management 4.6.1, OpenXR 1.17.1
**Plataformas de destino:** Meta Quest 3 (Android, OpenXR, controles Touch) e tela de computador (Editor ou navegador WebGL, mouse e teclado)
**Base de análise:** branch `feat/to-meta-quest`, a partir do commit `e95a7c4`. A versão anterior deste documento analisava só o WebGL em `main`.
**Especificação de origem:** `quebra cabeca iot/docs.md`

Os caminhos citados começam em `quebra cabeca iot/` (a pasta do projeto Unity), salvo indicação contrária.

---

## 1. Método e limites desta análise

A análise combina a leitura dos scripts, das configurações (`ProjectSettings/`, `Packages/`, `.asmdef`) e do workflow de build com execuções feitas numa cópia do projeto.

O que **foi** feito:

- Compilação do projeto com os pacotes de XR e execução dos testes de EditMode em batch: 288 testes, todos aprovados.
- Execução das partes da configuração do Quest que não dependem do módulo Android (Player, pipeline, contêiner XR e loader OpenXR), em batch.

O que **não** foi feito:

- Nenhuma build para Android foi gerada. O módulo Android do Unity não está instalado na máquina de desenvolvimento. O APK é gerado no GitHub Actions, e esse workflow ainda não foi executado.
- O app **não foi executado num Meta Quest 3**. A leitura real dos controles, a pose do raio, o conforto de movimento e o desempenho não foram medidos.
- Os testes de PlayMode não rodam em batch numa cópia do projeto (falham também no código original). Rode-os no Test Runner do Editor.
- Nenhuma build WebGL foi gerada nem testada em navegador nesta rodada.

Por isso, cada item abaixo diferencia "verificado" de "não verificado". Onde o status é "Não verificado", falta uma execução, não necessariamente há um defeito.
---

## 2. Enquadramento: o que o projeto é em termos de RA/RV

| Pergunta | Resposta | Evidência |
|---|---|---|
| Usa Realidade Aumentada (RA)? | **Não.** Não há câmera do dispositivo, passthrough, rastreamento do mundo real, âncoras, nem AR Foundation. | `Packages/manifest.json` não lista `com.unity.xr.arfoundation`. Nenhum script usa `ARSession`. |
| Usa Realidade Virtual (RV) com headset? | **Sim, no Meta Quest 3**, por OpenXR: renderização estéreo, rastreamento da cabeça e dos controles Touch, raio de apontamento e giro em passos. Não foi executado num aparelho. | `Packages/manifest.json` (`com.unity.xr.management`, `com.unity.xr.openxr`), `Scripts/XR/*`, `Editor/QuestSetup.cs`. |
| Funciona sem headset? | **Sim.** No navegador, o mesmo código roda na tela com mouse e teclado. No Editor sem headset, liga o **VR simulado**: os dois controles são desenhados, o direito segue o mouse e o painel VR substitui a interface plana (`F2` alterna). O VR real só liga quando `XRSettings.isDeviceActive` é verdadeiro. | `Scripts/LabBootstrap.cs`, `Scripts/XR/SimulatedHands.cs`. |
| Usa WebXR? | **Não.** A RV é nativa do Android (Quest). A versão WebGL continua sem suporte a headset. | O Unity não oferece WebXR oficial em WebGL. |

Resumo: o projeto aplica técnicas de **RV imersiva em headset standalone** (Meta Quest 3), mantendo o modo de tela como alternativa. O que o código tem de próximo à RA é a anotação espacial do sistema de ajuda (técnica T12), que sobrepõe marcadores a objetos virtuais e não ao mundo real.
---

## 3. Mapeamento das técnicas

Legenda de categoria: **RV** = técnica de ambiente virtual interativo, **Comum** = técnica de 3D em tempo real sem relação específica com RA/RV, **RA-like** = parecida com anotação de RA, mas aplicada a uma cena virtual.

| ID | Técnica | Categoria | Onde está | Como foi aplicada |
|---|---|---|---|---|
| T01 | Geometria procedural | Comum | `Scripts/ProceduralModels/*` (`ProceduralMeshes`, `ProceduralShapes`, `BreadboardModel`, `CableModel`, `ESP32Model`, `LEDModel`, `ResistorModel`, `TrafficLightModel`) | Todos os componentes são montados por código a partir de caixas, cilindros e malhas geradas (`MeshBuilder`). Não há modelos importados nem imagens 2D no lugar de objetos. Malhas repetidas são reaproveitadas por cache de parâmetros. |
| T02 | Escala física consistente | RV | `ProceduralModels/LabScale.cs` | Os modelos são descritos em milímetros reais e multiplicados por um fator único (`Factor = 3`). Mantém proporções reais e facilita agarrar peças com o mouse. |
| T03 | Ambiente 3D construído por código | RV | `Environment/LabEnvironment.cs`, `LabDecor.cs`, `LabLighting.cs` | Sala, bancada e mobiliário gerados em código. A decoração não tem colliders, para nunca bloquear a seleção de componentes. |
| T04 | Navegação em primeira pessoa com colisão | RV | `Interaction/LabCameraController.cs` | Câmera livre com deslocamento relativo à direção horizontal, limite de inclinação (±80°), limites da sala e volumes bloqueados. O movimento é resolvido eixo a eixo, então a câmera desliza nas paredes em vez de parar. |
| T05 | Abstração de dispositivos de entrada | RV | `Interaction/ILabInput.cs`, `IPointerInput.cs`, `KeyboardMouseInput.cs`, `MousePointerInput.cs` | O código de jogo lê apenas as interfaces. Outro dispositivo (controle de RV) entra como nova implementação, sem alterar a lógica. |
| T06 | Seleção por raio (ray picking) | RV | `Interaction/ObjectGrabber.cs` | `ScreenPointToRay` + `Physics.RaycastAll`, ordenado por distância (alcance máximo de 20 m). Objetos fixos, como o sinaleiro, são "atravessados" para permitir pegar componentes instalados dentro dele. |
| T07 | Manipulação direta com plano de arrasto | RV | `Components/ComponentBase.cs`, `Interaction/RayMath.cs`, `ObjectMovement.cs` | O objeto é erguido 5 cm e arrastado sobre um plano horizontal. A interseção raio-plano mantém o ponto agarrado sob o cursor. A posição é limitada à área da bancada e suavizada por interpolação exponencial. |
| T08 | Rotação de objeto com efeito lógico | RV | `Interaction/ObjectRotation.cs`, `Components/SnapPoint.cs` | Giro em torno do eixo vertical. A polaridade de um LED instalado é derivada da rotação escolhida pelo usuário, então girar o LED inverte a polaridade. |
| T09 | Encaixe magnético com guias visuais | RV | `Components/SnapPoint.cs` | O encaixe é atraído pela distância entre o raio do ponteiro e o ponto de encaixe. Há quatro estados de guia (oculto, disponível/azul, ativo/verde, rejeitado/vermelho). A compatibilidade (tipo, cor do LED, ocupação) é checada antes de aceitar. |
| T10 | Conexão por cabos manipuláveis | RV | `Components/CablePlug.cs`, `CableController.cs`, `ConnectionMarker.cs`, `LabContext.cs` | Cada ponta do cabo é um objeto agarrável. Ao aproximar de um pino ou furo, um marcador verde ou vermelho mostra se a conexão é válida. O fio é redesenhado a cada movimento. Soltar fora de um alvo deixa a ponta apoiada na bancada ou sobre o componente abaixo. |
| T11 | Feedback visual de estado | RV | `Components/VisualStateTinter.cs`, `ProceduralModels/MaterialFactory.cs` | Estados Normal, Hover, Carried, SnapValid e SnapInvalid trocam os materiais por cópias tingidas e em cache. Os materiais originais são restaurados ao voltar ao normal. |
| T12 | Anotação espacial (beacons) | RA-like | `Help/HelpHighlighter.cs`, `HelpManager.cs`, `Components/SnapPoint.cs` | Para a etapa de ajuda atual, uma esfera pulsante flutua sobre o alvo, ligada a ele por uma linha fina, e o local de encaixe é contornado. Os beacons não têm colliders, então não atrapalham a seleção. A ajuda só orienta e nunca move peças. |
| T13 | Iluminação emissiva reativa | RV | `Simulation/LedController.cs`, `ProceduralModels/LEDModel.cs` | O LED aceso troca para material emissivo e liga uma luz pontual na cor do LED. A luz é criada uma vez e só alternada, sem alocações durante a simulação. |
| T14 | Simulação lógica por ticks | RV | `Simulation/TrafficLightController.cs`, `Circuit/CircuitManager.cs` | Ciclo vermelho 5 s, verde 5 s, amarelo 2 s. A simulação só inicia com o circuito validado e para sozinha quando o usuário altera a montagem. Não calcula grandezas elétricas. |
| T15 | Validação lógica do circuito | Comum | `Circuit/CircuitValidator.cs`, `ValidationResult.cs`, `ConnectionData.cs` | Verifica componentes, polaridade, GPIOs, GND, resistores e curto-circuito. Cada problema tem código e mensagem em português, ordenados na sequência de montagem. |
| T16 | Interface sobreposta (HUD) | Comum | `UI/InterfaceManager.cs`, `UI/HelpPanel.cs`, `UI/ProgressManager.cs` | Usa IMGUI (modo imediato), com tamanhos proporcionais à altura da tela. `ObjectGrabber.PointerBlocker` impede pegar objetos através de botões e painéis. |
| T17 | Otimização para WebGL | Comum | `MaterialFactory`, `LabDecor`, `LabLighting`, `Editor/ShaderAnchors.cs`, `Editor/WebGLBuilder.cs` | Sem texturas. Materiais, malhas e tinturas em cache. Apenas uma luz direcional projeta sombras, e as luzes extras não projetam. Só peças grandes da decoração projetam sombra. O shader vem do pipeline ativo e é mantido na build por materiais âncora em `Resources/ShaderAnchors`, evitando que o shader seja removido da build. |

### 3.0. Técnicas do modo VR e do computador (Quest 3)

| ID | Técnica | Categoria | Onde está | Como foi aplicada |
|---|---|---|---|---|
| T18 | Corpo do usuário em espaço de rastreamento (XR origin) | RV | `XR/VrRig.cs` | Um objeto de origem fica no chão, com a câmera como filha. A pose da cabeça vem de `<XRHMD>/centerEyePosition` e `centerEyeRotation`. O modo de origem é "Floor", então a bancada fica na altura de uma bancada real. Andar é mover a origem, nunca a câmera. |
| T19 | Raio de apontamento do controle | RV | `XR/XrHand.cs`, `XR/VrControllerInput.cs`, `Interaction/IRayProvider.cs` | O raio sai da pose de apontamento (`pointerPosition` e `pointerRotation`) do controle direito. Se o runtime não der essa pose, usa a pose do cabo inclinada 35°. O `ObjectGrabber` usa o raio do controle no lugar do raio do mouse, sem mudar a lógica de pegar e encaixar. |
| T20 | Locomoção com giro em passos e movimento contínuo opcional | RV | `XR/VrLocomotion.cs` | O analógico direito gira a visão em passos de 30°, que causam menos enjoo que giro contínuo. O movimento contínuo com o analógico esquerdo é opcional (botão no painel), com as mesmas colisões da câmera de tela (limites da sala e volumes bloqueados, deslizando). O padrão é o teleporte (T27). |
| T21 | Interface em espaço de mundo | RV | `UI/World/WorldPanel.cs`, `WorldPanelPointer.cs`, `VrHud.cs` | Painéis de uGUI em espaço de mundo, com texto renderizado em 4x. O clique não usa o EventSystem: o ponteiro calcula onde o raio cruza o painel e qual botão está ali. Funciona igual com o raio do controle e com o mouse. Um bloqueio por raio impede pegar peças atrás de um painel. |
| T22 | Painel de montagem preso ao ambiente | RV | `UI/World/VrHud.cs` | O painel fica no cenário, ao lado da bancada, e não preso à cabeça (que cansa). O botão Y traz o painel para a frente do usuário. |
| T23 | Retorno visual do controle | RV | `XR/VrRig.cs` | Modelo procedural de cada controle seguindo a pose, raio com ponto de impacto e esconder o controle que perdeu o rastreamento. Não há retorno háptico. |
| T24 | Programação do microcontrolador como atividade na cena | Comum | `Esp/*`, `UI/World/EspComputerPanel.cs` | O computador da sala edita um programa Arduino reduzido (`pinMode`, `digitalWrite`, `delay`) com botões, sem digitar. O verificador explica erros em português e calcula o que os LEDs farão. A simulação toca o programa enviado à placa virtual. |
| T25 | Configuração reprodutível do Quest por código | Comum | `Editor/QuestSetup.cs`, `.github/workflows/build-quest-apk.yml` | Android, IL2CPP, ARM64, Vulkan, loader OpenXR, recurso Meta Quest e perfis Touch são definidos por script, e o APK é gerado no GitHub Actions. O loader OpenXR e os perfis Touch também são ligados para o Editor no PC, para o Play usar o Quest pelo Quest Link. Sem o módulo Android, a parte Android do OpenXR é pulada com aviso. |
| T27 | Teleporte por apontamento | RV | `XR/VrTeleport.cs`, `XR/VrLocomotion.cs` | O analógico esquerdo empurrado para a frente mira um arco balístico a partir do controle esquerdo, e um anel no chão mostra o destino: verde quando dá para ficar em pé ali, vermelho quando não dá (dentro da bancada, de móveis ou fora da sala). Ao soltar o analógico, o usuário salta para lá, sem deslizar a visão. Há uma folga entre o limiar de mirar (0,7) e o de soltar (0,3). É o padrão porque a Meta recomenda teleporte, blink e giro em passos como as técnicas mais confortáveis, e porque não exige espaço físico para andar. Não há fade (blink) no salto. |
| T28 | Estações de trabalho e partida perto da mesa | RV | `XR/VrNavigation.cs` (`VrStations`), `LabBootstrap.cs`, `UI/World/VrHud.cs` | Duas estações fixas: na frente da bancada (a 0,4 m do corpo da bancada, ao alcance) e na frente da tela do computador (a 1,3 m da tela, de frente para ela). O usuário começa na estação da bancada, e os botões Bancada e Computador do painel levam a cada uma e trazem o painel junto. Isso reduz o trajeto e o espaço necessários. |
| T29 | Postura sentado | RV | `XR/VrRig.cs` | Para quem joga sentado, o rig sobe até a altura dos olhos de 1,45 m, para a bancada ficar onde deve. O botão volta para a postura em pé. |
| T30 | Estabilização da mão ao ligar cabos | RV | `Components/TargetStabilizer.cs`, `Components/CablePlug.cs` | O pino escolhido para o cabo fica segurado, e o marcador só passa para outro pino depois que o raio fica 0,25 s mais perto dele (`CablePlug.SwitchDelaySeconds`). Ao sair de cima do pino e ao escolher o primeiro, não há atraso. Soltar o gatilho liga no pino em que o usuário estava firme. Ajuda quem tem tremor, e vale para pinos do ESP32, terminais do sinaleiro e furos da protoboard. O tempo é fixo no código: não há ainda uma opção no painel para ligar, desligar ou ajustar. |
| T31 | Tela do computador é o painel | RV | `UI/World/EspComputerPanel.cs` (`PlaceOn`), `Environment/LabDecor.cs` | O monitor da sala tem o tamanho do painel de programação (1,14 x 0,80 m) e o painel é desenhado sobre o vidro dele, 6 mm à frente. Antes o painel era maior que o monitor e flutuava 0,3 m à frente, o que parecia dois computadores um atrás do outro. |
| T32 | Modelo do controle Meta Quest Touch | RV | `XR/VrRig.cs` (`CreateControllerModel`), `XR/SimulatedHands.cs` | O controle virtual segue o desenho do controle do Quest 3: corpo cinza claro, cabeça arredondada com placa preta, direcional, dois botões e gatilho na frente do cabo. O direcional fica do lado de dentro e os botões do lado de fora, nas duas mãos. O raio sai da frente da cabeça. Substitui o prisma com esfera usado antes, para o usuário reconhecer onde está o gatilho. |
| T33 | Painel movido pelo usuário | RV | `UI/World/PanelDragger.cs`, `XR/XrHand.cs` (`GripHeld`), `LabBootstrap.cs` | Com o raio sobre o painel de montagem, o botão lateral (grip) do controle direito pega o painel de qualquer ponto, e o gatilho o pega fora dos botões. Enquanto está pego, o painel segue o raio, mantém o ponto pego sob o raio e fica de frente para o usuário. O analógico direito afasta ou aproxima (0,45 a 3 m). A altura fica entre 0,5 e 2,3 m. Ao soltar, o painel fica onde está. No VR simulado, o botão do meio do mouse faz o papel do grip. |
| T34 | Modelo do controle segue o raio e log no aparelho | RV | `XR/VrRig.cs`, `DeviceLog.cs` | O modelo do controle passou a seguir a pose do raio (aim), a mesma de onde o raio sai, em vez da pose da empunhadura. O plano de corte da câmera VR é 0,05 m, para o controle perto do corpo não ser cortado. Em um app instalado, `DeviceLog` grava as mensagens e erros do Unity em `Android/data/com.iotlab.quebracabecaiot/files/iotlab-log.txt` (legível pelo Explorer com o Quest conectado, sem adb) e, a cada 3 s no primeiro minuto, o estado dos controles. |
| T26 | VR simulado para trabalhar sem headset | RV | `Scripts/XR/SimulatedHands.cs`, `Scripts/LabBootstrap.cs`, `Editor/QuestPlayCheck.cs` | No Editor sem headset, o `LabBootstrap` desenha os dois controles (o direito aponta para onde o mouse aponta e o raio para no primeiro objeto ou painel) e troca a interface plana pelo painel VR. O mouse e o teclado continuam fazendo pegar e andar. Serve para testar o laboratório e os painéis, e não testa a leitura dos controles reais. `QuestPlayCheck` avisa no Console, ao dar Play, se o OpenXR do PC não está ativado. |

### 3.1. Técnicas de RA/RV ausentes

Estas técnicas não foram encontradas no projeto. Estão listadas para evitar que o documento seja lido como cobertura completa do tema.

| Técnica | Situação |
|---|---|
| Rastreamento do mundo real, âncoras, oclusão, passthrough (RA) | Ausente |
| Rastreamento de mãos (sem controles) | Ausente. Só controles Touch. |
| Vinheta de conforto e fade (blink) no teleporte | Ausente. O teleporte é instantâneo, e o movimento contínuo opcional não tem vinheta. |
| Áudio espacial | Ausente. O projeto não usa áudio. |
| Retorno háptico | Ausente |
| Manipulação com a mão (agarrar com a pose do cabo) | Ausente. Pegar é por raio e arrasto sobre a bancada. |
| WebXR | Ausente |
| Entrada por toque | Ausente |
### 3.2. Pontos de atenção do modo VR

1. **Pose do raio.** O ângulo do raio depende da pose de apontamento do runtime. Se o aparelho não a fornecer, o fallback inclina a pose do cabo em `XrHand.GripToAimPitchDegrees` (35°), valor que precisa ser conferido no Quest.
2. **Escala.** Os componentes são 3x maiores que os reais (`LabScale.Factor`), o que ajuda a pegá-los por raio. Em VR isso mudará a sensação de tamanho.
3. **Desempenho.** O pipeline "Mobile" usa MSAA 4x, sem HDR e escala 1. A cena tem muitos objetos de decoração, e o número de chamadas de desenho não foi medido num Quest.
4. **Conforto.** O padrão é teleporte com giro em passos. O movimento contínuo, que é opcional, não tem vinheta e pode causar enjoo em quem é sensível. Não há fade no teleporte, e o salto instantâneo pode desorientar no começo.
5. **Legibilidade.** O texto dos painéis usa a fonte embutida do Unity e é renderizado em 4x. A distância ideal de leitura não foi testada no headset.

---

## 4. Registro de conformidade com a especificação (`docs.md`)

| Requisito | Status | Evidência e observações |
|---|---|---|
| Obj. 1. Visualizar componentes em 3D | Implementado | Seção 3, T01. |
| Obj. 2. Pegar e movimentar | Implementado | T06, T07. |
| Obj. 3. Encaixar em posições | Implementado | T09. |
| Obj. 4. Conectar com cabos | Implementado | T10. |
| Obj. 5. Identificar conexões incorretas | Implementado | T15, mensagens em português. |
| Obj. 6. Validar automaticamente | Implementado | `CircuitValidator`, `CircuitManager`. |
| Obj. 7. Executar simulação do sinaleiro | Implementado | T14, temporização de 5 s, 5 s e 2 s conforme a tabela da especificação. |
| Obj. 8. Sistema de ajuda passo a passo | Implementado | `HelpManager`, `HelpPanel`, `HelpHighlighter`. |
| Obj. 9. Reiniciar a montagem a qualquer momento | **Parcial** | Há suporte interno (`CircuitManager` limpa o estado e os componentes têm salto imediato para a pose final). Não foi encontrado botão nem rotina de reinício completa. O comentário em `UI/InterfaceManager.cs` diz que o botão "é adicionado em uma fase posterior". |
| Estrutura de pastas e responsabilidades (seção 11) | Conforme | Todas as pastas e scripts sugeridos existem. Há scripts extras (`LabContext`, `LabDecor`, `HelpPanel`, `VisualStateTinter`) que não duplicam responsabilidade. |
| C# como linguagem interna, JavaScript só se necessário (seção 12) | Conforme | Não há `.jslib` nem JavaScript próprio. O template WebGL tem um bloco `<script>` do carregador. Ele não foi auditado linha a linha. |
| Geometrias procedurais, sem imagens 2D no lugar de componentes | Conforme | T01. |
| Arquitetura permite adaptação a RV | Conforme | T05 isolou a entrada por interfaces, e T18 a T22 implementam o modo Quest sem alterar a lógica do laboratório. A seção 3.2 lista o que ainda precisa ser conferido no aparelho. |
| Programar o ESP32 no computador da sala (pedido posterior à especificação) | Implementado | T24. A placa chega sem programa e a simulação só roda com um programa enviado. Guia em GUIA_PROGRAMACAO_ESP32.md. |
| Cores dos cabos iguais às legendas dos pinos | Implementado | O cabo, o disco do pino no ESP32 e o terminal no sinaleiro têm a cor do LED que o sinal aciona. A bancada tem 5 cabos, todos necessários. |
| Sem dependência do Unity Editor em runtime (diretriz 7) | Conforme | O código do Editor fica em `Assets/Editor/`. A única ponte para a build é `Resources/ShaderAnchors`, gerada por `ShaderAnchors.cs`. |
| Fase 7: testar no navegador e otimizar | **Parcial** | Existem builder (`WebGLBuilder`) e medidas de otimização (T17). Não há registro de teste em navegador, de medição de desempenho ou de compatibilidade. |
| Critério de conclusão (montar, validar, simular) | Não verificado | O fluxo está implementado e coberto por testes de EditMode. Não foi executado em navegador nem no Quest nesta análise. |

---

## 5. Registro de segurança e conformidade do processo de programação

Resultados: **Conforme** (verificado no código ou na configuração), **Parcial** (atende em parte), **Não verificado** (depende de execução ou de dados ausentes), **Ação** (precisa de correção).

| ID | Controle | Resultado | Evidência e método | Ação recomendada |
|---|---|---|---|---|
| S01 | Sem código `unsafe` | Conforme | `allowUnsafeCode: false` nos três `.asmdef` (Runtime, EditMode, PlayMode). | Nenhuma. |
| S02 | Sem comunicação de rede em runtime | Conforme | Busca por `UnityWebRequest`, `HttpClient`, `WebClient`, `System.Net` em todos os `.cs`: nenhuma ocorrência. `Assets/WebGLTemplates/IoTLab/index.html` não referencia URLs externas. | Nenhuma. |
| S03 | Sem persistência local nem leitura/escrita de arquivos em runtime | Conforme | `PlayerPrefs`, `File.` e `Directory.` só aparecem em `Assets/Editor/LabPreview.cs` (ferramenta de Editor, que grava PNG). | Nenhuma. |
| S04 | Sem reflexão, carga dinâmica de assemblies, processos ou `OpenURL` | Conforme | Busca por `Reflection`, `Assembly`, `Process.`, `Application.OpenURL`, `DllImport`, `BinaryFormatter`: nenhuma ocorrência. | Nenhuma. |
| S05 | Segredos fora do repositório | Conforme | Busca por `api_key`, `secret`, `password`, `token`, `bearer` em `Assets/`, `Packages/` e `ProjectSettings/`. Só houve dois campos de plataforma do Unity, ambos vazios (`ps4NPTitleSecret`, `metroCertificatePassword`). | Fazer varredura do histórico Git com uma ferramenta dedicada (por exemplo gitleaks) antes de publicar. A busca desta análise não cobriu o histórico. |
| S06 | Validação de entrada nas fronteiras | Conforme | Regras de compatibilidade antes de aceitar encaixe (`SnapPoint.CanAccept`) e conexão (`CableController.CanConnect`). Posições limitadas à bancada (`ObjectMovement.ClampToArea`, `CablePlug.ClampToBench`). Alcance de seleção limitado (20 m). Pitch da câmera limitado. | Nenhuma. |
| S07 | Entradas do usuário limitadas a ponteiro, teclado e controles, sem campos de texto livre | Conforme | `KeyboardMouseInput`, `MousePointerInput` e `XrHand` leem apenas botões, gatilho, analógicos e poses. O programa do ESP32 é montado com botões, sem texto digitado, e cada valor é limitado (pinos da lista, atrasos de 0,5 a 10 s, no máximo 6 e 12 linhas). | Nenhuma. |
| S08 | Tratamento de ausência de dependências | Conforme | `ObjectGrabber` e `LabCameraController` registram aviso e interrompem a lógica quando falta a implementação de entrada ou a câmera. | Nenhuma. |
| S09 | Telemetria e coleta de dados | **Parcial** | `ProjectSettings/UnityConnectSettings.asset` está com Analytics, Purchasing, Insights e relatório de falhas desligados (`m_Enabled: 0`). Porém `ProjectSettings.asset` tem `submitAnalytics: 1` e o módulo `com.unity.modules.unityanalytics` está no manifesto. Não foi possível confirmar nesta análise o efeito do `submitAnalytics`. | Conferir no Editor (Project Settings, Services) o que `submitAnalytics` controla e remover o módulo de analytics do manifesto se não for usado. |
| S10 | Dados pessoais (LGPD) | Conforme (por design) | Sem rede, sem persistência e sem campos de identificação, o código não coleta nem trata dados pessoais. Isso não cobre o ambiente de hospedagem nem o carregador do Unity. | Registrar a política de privacidade na hospedagem, se houver publicação. |
| S11 | Dependências: versões fixas e arquivo de lock | Conforme | `Packages/manifest.json` com versões explícitas e `Packages/packages-lock.json` versionado. Editor fixado em `6000.6.8f1` (`ProjectSettings/ProjectVersion.txt`). | Nenhuma. |
| S12 | Dependências: pacotes pré-lançamento e sem uso em runtime | **Parcial** | `com.unity.ai.assistant 2.22.0-pre.1` é pré-lançamento e é uma ferramenta de Editor. Ele traz uma biblioteca nativa que não liga em WebGL, o que exigiu contornar com o símbolo `APP_UI_EDITOR_ONLY` em `WebGLBuilder.KeepEditorOnlyPackagesOutOfThePlayer`. `com.unity.ai.inference` também consta e nenhum script o usa. | Remover os dois pacotes se o time não os usa. Isso elimina o contorno e reduz a superfície de dependências. |
| S13 | Ativos de terceiros e licenças | Parcial | Não há texturas, modelos ou áudio de terceiros. Permanecem arquivos do template do Unity (`Assets/TutorialInfo/*`, `Assets/Readme.asset`, `URP.png`) e as imagens do template WebGL padrão (logos do Unity). Os termos de licença não foram analisados. | Remover o material de tutorial, se não for necessário. Confirmar com o jurídico o uso dos logos do Unity na página publicada. |
| S14 | Configuração de build WebGL | Conforme | `webGLExceptionSupport: 1` (apenas exceções lançadas explicitamente), `webGLDebugSymbols: 0`, `stripEngineCode: 1`. Compressão desativada por decisão documentada em `WebGLBuilder.cs`, para servir em servidor estático simples. | Em produção, avaliar compressão no servidor. Configurar cabeçalhos de segurança (CSP, `X-Content-Type-Options`) na hospedagem, que está fora deste repositório. |
| S15 | Memória e desempenho em WebGL | Não verificado | `webGLMemorySize` e `webGLInitialMemorySize` em 32 MB. Não há medição no navegador. | Medir o consumo na build real e ajustar. |
| S16 | Higiene do repositório | Conforme | `.gitignore` do Unity em `quebra cabeca iot/` exclui `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Build/`. Dos 242 arquivos versionados, nenhum está nesses diretórios. | Nenhuma. |
| S17 | Normalização de quebra de linha | Parcial | Durante o `git add`, o Git avisou que LF será convertido em CRLF em quase todos os arquivos. Não há `.gitattributes`. | Adicionar `.gitattributes` com `* text=auto` e regras para arquivos do Unity, para evitar diffs só de fim de linha. |
| S18 | Codificação dos arquivos | Conforme | Os `.cs` foram lidos em UTF-8 e nenhum apresentou texto corrompido. As mensagens em português estão corretas. | Nenhuma. |
| S19 | Testes automatizados | **Parcial** | 288 testes de EditMode (`Phase1` a `Phase6`, `LabDecorTests`, `EspProgramTests`, `EspComputerPanelTests`, `WorldPanelTests`, `VrTests`), todos aprovados em batch numa cópia do projeto. Os 4 testes de PlayMode (`SceneSmokeTests`) não rodam em batch numa cópia e não foram confirmados. Os `.asmdef` de teste só compilam com `UNITY_INCLUDE_TESTS`, e o código de teste não vai para a build. Os testes não leem os controles reais do Quest. | Rodar o PlayMode no Test Runner do Editor. Arquivar o relatório. Incluir os testes de EditMode no workflow do GitHub. |
| S20 | Build reproduzível | Conforme | `WebGLBuilder.Build` roda por menu e por linha de comando (`-executeMethod IoTLab.Editor.WebGLBuilder.Build`), falha com exceção se a build falhar e registra erros, avisos e tamanho. | Nenhuma. |
| S21 | Revisão do código por segunda pessoa | **Parcial** | O histórico tem três commits diretos em `main`, sem pull requests. O `docs.md` (seção 14) prevê desenvolvimento assistido por IA, e o manifesto inclui o pacote de IA do Unity. Código gerado por IA exige revisão humana. Não há evidência de revisão registrada. | Adotar pull requests com ao menos uma revisão e proteger a branch `main`. Registrar no PR quando o código tiver sido gerado ou assistido por IA. |
| S22 | Rastreabilidade entre requisito, código e teste | Parcial | A estrutura por fases (`Phase1` a `Phase6`) acompanha a ordem de desenvolvimento do `docs.md`. Não há matriz formal que ligue cada requisito a um teste. A seção 4 deste documento é a primeira versão dessa matriz. | Acrescentar o identificador do requisito nos nomes ou comentários dos testes. |

| S23 | Workflow de build com privilégio mínimo | Conforme | ``.github/workflows/build-quest-apk.yml`` declara ``permissions: contents: read``, não dá segredos a pull requests de forks e falha cedo, com mensagem clara, se faltarem os segredos da licença. | Nenhuma. |
| S24 | Segredos da licença Unity no CI | **Parcial** | A licença (``UNITY_LICENSE``), o e-mail e a senha da conta Unity ficam em GitHub Secrets, nunca no repositório, e só são lidos pelo passo de build. O CI usa a senha da conta Unity para reativar a licença. | Usar uma conta Unity dedicada ao CI, com senha própria. Rodar o workflow só em branches do próprio repositório. |
| S25 | Ações de terceiros do workflow | **Parcial** | ``actions/checkout``, ``actions/cache`` e ``actions/upload-artifact`` estão na versão principal ``v4``, e ``game-ci/unity-builder`` em ``v5.0.1``. Tags de versão podem ser movidas pelo autor. | Fixar as ações pelo hash do commit, com o Dependabot atualizando. |
| S26 | Assinatura e permissões do APK | **Parcial** | O APK sai assinado com a chave de depuração do Unity, adequada para instalar direto no headset e inadequada para a loja da Meta. ``QuestSetup`` desliga a permissão de internet (``forceInternetPermission`` e ``forceRemoveInternetPermission``). Nenhuma chave de assinatura está no repositório. O manifesto final não foi inspecionado, porque nenhum APK foi gerado ainda. | Conferir as permissões do APK gerado (``aapt dump permissions``). Para publicar, criar um keystore próprio e guardá-lo em segredos. |
| S27 | Build do Quest reproduzível | **Parcial** | ``QuestSetup.Configure`` aplica as configurações por código, e as partes que não dependem do módulo Android foram executadas em batch, duas vezes seguidas, com o mesmo resultado (Player, pipeline, contêiner XR e loader OpenXR para PC e Android, e perfis Touch para o PC). O recurso Meta Quest, os perfis de controle do Android e a geração do APK só existem com o módulo Android e rodam apenas no GitHub Actions. | Executar o workflow e arquivar o log da primeira build. |
| S28 | Dependências de XR | Conforme | ``com.unity.xr.management 4.6.1`` e ``com.unity.xr.openxr 1.17.1`` são versões estáveis do Unity, fixadas no manifesto e no lock. Nenhum pacote de terceiros foi acrescentado. | Nenhuma. |
| S29 | Acesso a tipos internos de um pacote | **Parcial** | ``QuestSetup`` chama ``OpenXRPackageSettings.GetOrCreateInstance`` por reflexão, porque a classe é interna ao pacote e é a única forma de criar as configurações do OpenXR por script. Isso só roda no Editor. Se o pacote mudar, o método falha com mensagem clara. | Rever esse trecho ao atualizar ``com.unity.xr.openxr``. |

---

## 6. Registro de eventos do processo (repositório)

| Evento | Detalhe |
|---|---|
| `e74b5a7` Initial commit | Repositório criado só com `README.md`. |
| `8110fd9` Add Unity project for IoT lab puzzle | O projeto Unity estava em uma pasta com um repositório Git próprio, sem commits e sem remoto, que impedia o versionamento. Esse `.git` interno foi movido para backup em `C:\Users\arthur_b_mourao\Downloads\quebra-cabeca-iot-nested-git-backup` e pode ser apagado. Foi criado o `.gitignore` do Unity. Foram enviados 168 arquivos. |
| `dffb40b` uptaded the project | Atualização posterior do projeto, com os arquivos versionados passando a 242. |
| `74795db` e `e95a7c4` | Documentação técnica e correções de cores dos cabos e do cabo excedente (agora 5 cabos, todos usados). |
| Branch `feat/to-meta-quest` | Conversão para o Meta Quest 3: pacotes de XR, rig e controles, painéis em espaço de mundo, computador de programação do ESP32, configuração do Quest por código e workflow do GitHub Actions. Alterações ainda sem commit no momento desta análise. |

---

## 7. Riscos e ações priorizadas

| Prioridade | Ação | Itens relacionados |
|---|---|---|
| Alta | Criar os segredos `UNITY_LICENSE`, `UNITY_EMAIL` e `UNITY_PASSWORD`, rodar o workflow e conferir o log da primeira build do APK. | S24, S27 |
| Alta | Instalar o APK num Quest 3 e conferir a pose do raio, o conforto de movimento, a legibilidade dos painéis e o desempenho (taxa de quadros). | Seção 3.2 |
| Alta | Rodar os 4 testes de PlayMode no Test Runner do Editor. | S19 |
| Média | Implementar o botão e a rotina de reinício da montagem, o único objetivo funcional incompleto. | Obj. 9 |
| Média | Conferir as permissões do APK gerado e, para publicar, criar um keystore próprio. | S26 |
| Média | Fixar as ações do workflow por hash e usar uma conta Unity dedicada ao CI. | S24, S25 |
| Média | Varrer o histórico Git em busca de segredos antes de qualquer publicação. | S05 |
| Média | Esclarecer o `submitAnalytics: 1` e remover o módulo de analytics, se não for usado. | S09 |
| Média | Remover `com.unity.ai.assistant` e `com.unity.ai.inference` se não forem usados, junto com o contorno no `WebGLBuilder`. | S12 |
| Média | Adotar pull requests com revisão e proteção da `main`. | S21 |
| Baixa | Acrescentar vinheta de conforto ao andar e retorno háptico ao pegar peças. | Seção 3.1 |
| Baixa | Adicionar `.gitattributes`. Remover o material de tutorial do template. | S13, S17 |
