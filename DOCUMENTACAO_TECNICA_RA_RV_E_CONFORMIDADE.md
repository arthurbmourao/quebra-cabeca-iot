# Documento técnico: mapeamento de técnicas de RA/RV e registro de conformidade e segurança

**Projeto:** Laboratório virtual IoT, montagem de sinaleiro com ESP32 (`quebra cabeca iot/`)
**Motor e versão:** Unity 6000.6.8f1, URP 17.6.0, Input System 1.20.1
**Plataforma de destino:** WebGL (navegador), interação por mouse e teclado
**Base de análise:** commit `dffb40b` da branch `main`
**Especificação de origem:** `quebra cabeca iot/docs.md`

Os caminhos citados começam em `quebra cabeca iot/` (a pasta do projeto Unity), salvo indicação contrária.

---

## 1. Método e limites desta análise

A análise é estática. Ela se baseia na leitura dos scripts, dos arquivos de configuração (`ProjectSettings/`, `Packages/`, `.asmdef`), do template WebGL e do histórico Git, mais buscas por padrões no código.

O que **não** foi feito:

- O projeto não foi aberto no Unity Editor.
- Os testes automatizados não foram executados.
- Nenhuma build WebGL foi gerada nem testada em navegador.
- Não houve medição de desempenho, nem teste com headset ou dispositivo móvel.

Por isso, cada item abaixo traz uma coluna de status que diferencia "verificado no código" de "não verificado". Onde o status é "Não verificado", falta uma execução, não necessariamente há um defeito.

---

## 2. Enquadramento: o que o projeto é em termos de RA/RV

| Pergunta | Resposta | Evidência |
|---|---|---|
| Usa Realidade Aumentada (RA)? | **Não.** Não há câmera do dispositivo, rastreamento do mundo real, âncoras, nem AR Foundation. | `Packages/manifest.json` não lista `com.unity.xr.arfoundation`. Nenhum script usa `ARSession`. |
| Usa Realidade Virtual (RV) com headset? | **Não.** Não há WebXR, OpenXR, renderização estereoscópica nem rastreamento de cabeça ou controles. | Nenhum script referencia `UnityEngine.XR`, `XRSettings` ou `WebXR`. O manifesto só traz o módulo nativo `com.unity.modules.xr`, que o Unity inclui por padrão. `ProjectSettings/XRSettings.asset` está com valores padrão. |
| É um ambiente 3D imersivo? | **Sim, em modo desktop.** Sala 3D navegável em primeira pessoa, com manipulação direta de objetos por raio. | `LabCameraController`, `ObjectGrabber`, `LabEnvironment`, `LabDecor`. |
| Está preparado para RV no futuro? | **Parcialmente.** A entrada está isolada por interfaces, mas a interface de usuário e a seleção por raio assumem uma tela. | Seção 4. |

Resumo: o projeto aplica técnicas típicas de **RV não imersiva (desktop VR)**. O que o código tem de próximo à RA é a anotação espacial do sistema de ajuda (seção 3, técnica T12), que sobrepõe marcadores a objetos virtuais e não ao mundo real.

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

### 3.1. Técnicas de RA/RV ausentes

Estas técnicas não foram encontradas no projeto. Estão listadas para evitar que o documento seja lido como cobertura completa do tema.

| Técnica | Situação |
|---|---|
| Rastreamento de cabeça e controles (6DoF) | Ausente |
| Renderização estereoscópica (WebXR/OpenXR) | Ausente |
| Locomoção confortável de RV (teletransporte, vinheta) | Ausente. O deslocamento atual é de câmera livre, que causaria desconforto em um headset. |
| Rastreamento do mundo real, âncoras, oclusão (RA) | Ausente |
| Áudio espacial | Ausente. O projeto não usa áudio. |
| Retorno háptico | Ausente |
| Interface em espaço de mundo (World Space UI) | Ausente. A UI é IMGUI em espaço de tela. |
| Entrada por toque | Ausente. Só mouse e teclado. |

### 3.2. Pontos que travam uma migração para RV

1. **UI em espaço de tela.** IMGUI não é exibida corretamente em headset. Seria preciso migrar para uma UI em espaço de mundo.
2. **Seleção baseada em `ScreenPointToRay`.** `ObjectGrabber` converte uma posição de tela em raio. Um controle de RV fornece o raio diretamente. A interface `IPointerInput` hoje expõe `ScreenPosition`, e precisaria expor um `Ray`.
3. **Câmera livre.** `LabCameraController` move a câmera por velocidade. Em RV a cabeça controla a câmera e a locomoção precisa ser reprojetada.
4. **Suporte WebXR.** O Unity não oferece suporte oficial a WebXR em builds WebGL. Seria necessário avaliar uma solução de terceiros. Isso é uma hipótese a validar e já está previsto em `docs.md` (seção 12).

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
| Arquitetura permite futura adaptação a RV | Parcial | T05 atende à entrada. A seção 3.2 lista o que falta. |
| Sem dependência do Unity Editor em runtime (diretriz 7) | Conforme | O código do Editor fica em `Assets/Editor/`. A única ponte para a build é `Resources/ShaderAnchors`, gerada por `ShaderAnchors.cs`. |
| Fase 7: testar no navegador e otimizar | **Parcial** | Existem builder (`WebGLBuilder`) e medidas de otimização (T17). Não há registro de teste em navegador, de medição de desempenho ou de compatibilidade. |
| Critério de conclusão (montar, validar, simular no navegador) | Não verificado | O fluxo está implementado em código, mas não foi executado em navegador nesta análise. |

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
| S07 | Entradas do usuário limitadas a ponteiro e teclado, sem campos de texto livre | Conforme | `KeyboardMouseInput` e `MousePointerInput` leem apenas botões, posição, rolagem e eixos. | Nenhuma. |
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
| S19 | Testes automatizados | Não verificado | 204 testes de EditMode (`Phase1` a `Phase6`, `LabDecorTests`) e 4 testes de PlayMode (`SceneSmokeTests`). Os `.asmdef` de teste só compilam com `UNITY_INCLUDE_TESTS`, e o código de teste não vai para a build. Não há relatório de execução no repositório e os testes não foram rodados nesta análise. | Executar no Test Runner e arquivar o relatório. Incluir a execução em integração contínua. |
| S20 | Build reproduzível | Conforme | `WebGLBuilder.Build` roda por menu e por linha de comando (`-executeMethod IoTLab.Editor.WebGLBuilder.Build`), falha com exceção se a build falhar e registra erros, avisos e tamanho. | Nenhuma. |
| S21 | Revisão do código por segunda pessoa | **Parcial** | O histórico tem três commits diretos em `main`, sem pull requests. O `docs.md` (seção 14) prevê desenvolvimento assistido por IA, e o manifesto inclui o pacote de IA do Unity. Código gerado por IA exige revisão humana. Não há evidência de revisão registrada. | Adotar pull requests com ao menos uma revisão e proteger a branch `main`. Registrar no PR quando o código tiver sido gerado ou assistido por IA. |
| S22 | Rastreabilidade entre requisito, código e teste | Parcial | A estrutura por fases (`Phase1` a `Phase6`) acompanha a ordem de desenvolvimento do `docs.md`. Não há matriz formal que ligue cada requisito a um teste. A seção 4 deste documento é a primeira versão dessa matriz. | Acrescentar o identificador do requisito nos nomes ou comentários dos testes. |

---

## 6. Registro de eventos do processo (repositório)

| Evento | Detalhe |
|---|---|
| `e74b5a7` Initial commit | Repositório criado só com `README.md`. |
| `8110fd9` Add Unity project for IoT lab puzzle | O projeto Unity estava em uma pasta com um repositório Git próprio, sem commits e sem remoto, que impedia o versionamento. Esse `.git` interno foi movido para backup em `C:\Users\arthur_b_mourao\Downloads\quebra-cabeca-iot-nested-git-backup` e pode ser apagado. Foi criado o `.gitignore` do Unity. Foram enviados 168 arquivos. |
| `dffb40b` uptaded the project | Atualização posterior do projeto, com os arquivos versionados passando a 242. Não analisado em detalhe além da contagem. |

---

## 7. Riscos e ações priorizadas

| Prioridade | Ação | Itens relacionados |
|---|---|---|
| Alta | Executar os 208 testes e arquivar o relatório. Gerar e abrir a build WebGL em um navegador. | S15, S19, critério de conclusão |
| Alta | Implementar o botão e a rotina de reinício da montagem, que é o único objetivo funcional incompleto. | Obj. 9 |
| Média | Varrer o histórico Git em busca de segredos antes de qualquer publicação. | S05 |
| Média | Esclarecer o `submitAnalytics: 1` e remover o módulo de analytics, se não for usado. | S09 |
| Média | Remover `com.unity.ai.assistant` e `com.unity.ai.inference` se não forem usados, junto com o contorno no `WebGLBuilder`. | S12 |
| Média | Adotar pull requests com revisão e proteção da `main`. | S21 |
| Baixa | Adicionar `.gitattributes`. Remover o material de tutorial do template. | S13, S17 |
| Baixa | Se a RV for um objetivo real, tratar os quatro pontos da seção 3.2 como um projeto à parte, começando pela avaliação de WebXR. | Seção 3.2 |
