# DOCUMENTO DE APOIO — PROJETO VR IoT: MONTAGEM DE SINALEIRO COM ESP32

**Tipo de projeto:** Laboratório virtual interativo / Quebra-cabeça 3D  
**Plataforma:** Unity Hub — Build WebGL  
**Tecnologia:** Unity, C# e JavaScript para integrações com o navegador, quando necessário  
**Modelagem:** Geometria 3D procedural, priorizando componentes criados por código  
**Tema:** Internet das Coisas (IoT) e automação

---

# 1. VISÃO GERAL DO PROJETO

O projeto consiste no desenvolvimento de um laboratório virtual tridimensional no qual o usuário deverá montar um circuito eletrônico de um sinaleiro utilizando um ESP32.

A experiência deverá funcionar como um quebra-cabeça interativo. Os componentes estarão inicialmente separados e distribuídos sobre uma bancada. O usuário deverá identificar, pegar, movimentar, posicionar e conectar cada componente corretamente para concluir a montagem.

Após a montagem, o usuário poderá executar o circuito virtual e observar o funcionamento do sinaleiro, com alternância entre as luzes vermelha, amarela e verde.

O sistema também deverá possuir uma funcionalidade de ajuda, responsável por orientar o usuário durante todo o processo de montagem, apresentando instruções passo a passo.

**Objetivo principal:** proporcionar uma experiência educativa que ensine conceitos básicos de eletrônica, montagem de circuitos, ESP32 e IoT por meio de interação tridimensional.

# 2. OBJETIVOS FUNCIONAIS

O projeto deverá permitir:

1. Visualizar todos os componentes em 3D.
2. Pegar e movimentar componentes livremente.
3. Encaixar componentes em posições específicas.
4. Conectar os componentes utilizando cabos virtuais.
5. Identificar conexões incorretas.
6. Validar automaticamente a montagem.
7. Executar uma simulação do funcionamento do sinaleiro.
8. Consultar um sistema de ajuda com instruções passo a passo.
9. Reiniciar a montagem a qualquer momento.

# 3. COMPONENTES DO PROJETO

Todos os componentes deverão possuir representação tridimensional, inclusive os elementos eletrônicos menores.

## 3.1. ESP32

Representação de uma placa de desenvolvimento ESP32.

Características visuais:
- Placa de circuito impresso verde ou azul.
- Módulo metálico Wi-Fi.
- Conector USB.
- Pinos GPIO.
- Identificação visual dos pinos utilizados.

Pinos utilizados no projeto:

| Pino ESP32 | Função |
|---|---|
| GPIO 25 | LED vermelho |
| GPIO 26 | LED amarelo |
| GPIO 27 | LED verde |
| GND | Referência elétrica |

## 3.2. LEDs

O sinaleiro deverá possuir três LEDs independentes:

- LED vermelho.
- LED amarelo.
- LED verde.

Cada LED deverá ser um objeto tridimensional independente, permitindo que o usuário pegue e posicione cada um.

Características:
- Corpo cilíndrico.
- Cúpula arredondada.
- Dois terminais metálicos.
- Material emissivo quando ligado.
- Material opaco quando desligado.

## 3.3. Resistores

Três resistores deverão ser utilizados para limitar a corrente dos LEDs.

Características:
- Corpo cilíndrico.
- Terminais metálicos.
- Faixas coloridas representando o valor da resistência.

Valor de referência: 220 Ω por LED, considerando uma alimentação de 3,3 V e LEDs adequados a essa tensão.

## 3.4. Protoboard

Representação tridimensional de uma protoboard.

Características:
- Base branca.
- Furos individuais.
- Barramentos laterais de alimentação.
- Identificação de linhas e colunas.

A protoboard deverá permitir que os terminais dos componentes sejam posicionados em furos específicos.

## 3.5. Cabos jumper

Os cabos serão responsáveis pelas conexões entre ESP32, protoboard, resistores e LEDs.

Características:
- Representação tridimensional.
- Cores diferentes para facilitar a identificação.
- Extremidades metálicas.
- Possibilidade de conectar e desconectar.
- Ajuste visual do comprimento conforme os pontos conectados.

Cores (cada sinal usa a cor do LED que aciona, a mesma da legenda do pino no ESP32 e do terminal no sinaleiro):
- Vermelho: sinal GPIO 25 (LED vermelho).
- Amarelo: sinal GPIO 26 (LED amarelo).
- Verde: sinal GPIO 27 (LED verde).
- Preto: GND (dois cabos: ESP32 até a protoboard e protoboard até o retorno do sinaleiro).

São 5 cabos no total. Não há cabo de alimentação positiva, porque o circuito só precisa dos três GPIOs e do GND.

## 3.6. Estrutura do sinaleiro

O projeto deverá apresentar uma estrutura física tridimensional de um semáforo.

Características:
- Carcaça vertical.
- Três compartimentos circulares.
- LEDs posicionados verticalmente.
- Vermelho na parte superior.
- Amarelo na parte central.
- Verde na parte inferior.

A estrutura deverá permitir a instalação dos LEDs durante a montagem.

# 4. MODELAGEM 3D

A modelagem deverá ser realizada priorizando a criação procedural de objetos.

Não utilizar imagens planas como substituição dos componentes.

Cada componente deverá ser construído utilizando geometrias tridimensionais, materiais e objetos independentes.

Exemplos:
- ESP32: combinação de cubos, cilindros e pequenos blocos.
- LED: cilindro, esfera parcial e terminais metálicos.
- Resistor: cilindro e terminais.
- Protoboard: bloco retangular com furos.
- Cabos: curvas ou segmentos cilíndricos.
- Sinaleiro: combinação de blocos e cilindros.

Os modelos deverão possuir proporções visualmente coerentes com os componentes reais.

**Importante:** utilizar C# para geração procedural de Meshes e objetos dentro do Unity. JavaScript poderá ser utilizado para funcionalidades externas do navegador, mas não deverá ser tratado como substituto da API de modelagem do Unity.

# 5. MECÂNICA DO QUEBRA-CABEÇA

O usuário deverá montar o circuito a partir dos componentes disponíveis na bancada.

## 5.1. Estado inicial

Quando o laboratório for iniciado:
- A bancada estará vazia de componentes instalados.
- Todos os componentes estarão disponíveis para interação.
- A estrutura do sinaleiro estará posicionada na bancada.
- O ESP32, protoboard, resistores, LEDs e cabos estarão separados.

## 5.2. Seleção e movimentação

O usuário deverá conseguir:
- Selecionar um componente.
- Pegar o componente.
- Movimentá-lo pelo ambiente.
- Girá-lo.
- Soltá-lo.

A interação deverá ser intuitiva e apresentar feedback visual.

Quando um objeto estiver selecionado, poderá receber um contorno ou destaque.

## 5.3. Sistema de encaixe

Cada componente deverá possuir uma posição de encaixe definida.

Quando o usuário aproximar um objeto da posição correta:
- O sistema deverá identificar a proximidade.
- A posição de encaixe deverá ser destacada.
- O objeto poderá ser encaixado automaticamente quando estiver suficientemente próximo.

Caso o objeto seja colocado em uma posição incorreta, deverá permanecer disponível para nova tentativa.

O encaixe deverá verificar também a compatibilidade do componente com o local.

## 5.4. Sistema de conexão

Os cabos deverão conectar pontos específicos dos componentes.

Cada componente deverá possuir pontos de conexão identificados.

Exemplo:

ESP32:
- GPIO 25
- GPIO 26
- GPIO 27
- GND

LED:
- Ânodo (+)
- Cátodo (-)

Resistor:
- Terminal 1
- Terminal 2

O sistema deverá permitir conectar as extremidades dos cabos aos pontos correspondentes.

As conexões deverão ser armazenadas logicamente para posterior validação.

# 6. LÓGICA DO CIRCUITO

O circuito deverá representar um sinaleiro de três LEDs controlado pelo ESP32.

Ligação lógica proposta:

| Saída ESP32 | Componente |
|---|---|
| GPIO 25 | Resistor do LED vermelho |
| GPIO 26 | Resistor do LED amarelo |
| GPIO 27 | Resistor do LED verde |
| GND | Retorno comum dos LEDs |

Cada LED deverá possuir seu próprio resistor de 220 Ω em série.

A montagem deverá respeitar a polaridade dos LEDs.

A alimentação e o retorno deverão ser conectados corretamente por meio da protoboard.

A simulação não precisará reproduzir eletricamente todos os fenômenos físicos. Será suficiente implementar uma lógica de validação das conexões e uma simulação funcional coerente com o circuito proposto.

# 7. VALIDAÇÃO DA MONTAGEM

O sistema deverá possuir um mecanismo que verifique se o circuito foi montado corretamente.

A validação deverá considerar:

1. Presença de todos os componentes necessários.
2. Posicionamento correto dos componentes.
3. Conexão dos GPIOs correspondentes.
4. Presença dos resistores.
5. Polaridade correta dos LEDs.
6. Conexão do GND.
7. Ausência de conexões incompatíveis.

Caso alguma etapa esteja incorreta, o sistema deverá apresentar uma mensagem explicativa.

Exemplos:

- "O LED vermelho ainda não foi conectado."
- "O resistor do LED amarelo está ausente."
- "A polaridade do LED verde está invertida."
- "O GND do circuito não está conectado."

Quando todas as condições forem atendidas, o sistema deverá liberar a execução do sinaleiro.

# 8. SISTEMA DE AJUDA — PASSO A PASSO

O laboratório deverá possuir um botão de ajuda sempre acessível.

Ao ativar a ajuda, o sistema deverá apresentar instruções sequenciais para orientar a montagem.

A ajuda não deverá montar o circuito automaticamente. Sua função será orientar o usuário.

## Etapas sugeridas

**Etapa 1 — Posicionar a protoboard**

Instrução: localize a protoboard e posicione-a na bancada.

Feedback: destacar a posição correta de encaixe.

**Etapa 2 — Instalar os LEDs**

Instrução: posicione os três LEDs na estrutura do sinaleiro, respeitando a ordem das cores.

Feedback: destacar o compartimento correspondente.

**Etapa 3 — Posicionar os resistores**

Instrução: conecte um resistor em série com cada LED.

Feedback: destacar os pontos de conexão dos resistores.

**Etapa 4 — Posicionar o ESP32**

Instrução: instale a placa ESP32 na área indicada da bancada.

Feedback: destacar a posição correta da placa.

**Etapa 5 — Realizar as conexões**

Instrução: conecte os GPIOs 25, 26 e 27 aos respectivos circuitos dos LEDs e conecte o GND ao retorno comum.

Feedback: destacar os terminais de origem e destino de cada cabo.

**Etapa 6 — Verificar o circuito**

Instrução: revise as conexões e clique em validar montagem.

Feedback: apresentar os erros encontrados, caso existam.

**Etapa 7 — Executar o sinaleiro**

Instrução: após a validação, execute a simulação.

Feedback: apresentar a sequência de funcionamento.

## Comportamento do sistema de ajuda

- Permitir avançar e voltar entre as etapas.
- Apresentar texto explicativo.
- Destacar visualmente os objetos relacionados à etapa.
- Indicar os pontos de encaixe.
- Permitir fechar e reabrir a ajuda.
- Manter o progresso do usuário.
- Não impedir que o usuário tente realizar as etapas sozinho.

# 9. SIMULAÇÃO DO SINALEIRO

Após a montagem correta, deverá ser disponibilizado um botão para iniciar a simulação.

Sequência sugerida:

| Estado | LED vermelho | LED amarelo | LED verde | Duração |
|---|---|---|---|---|
| 1 | Ligado | Desligado | Desligado | 5 segundos |
| 2 | Desligado | Desligado | Ligado | 5 segundos |
| 3 | Desligado | Ligado | Desligado | 2 segundos |
| 4 | Reinicia | | | |

A sequência deverá se repetir continuamente até que o usuário interrompa a execução.

Quando um LED estiver ligado:
- Sua cúpula deverá emitir luz.
- O material deverá apresentar brilho.
- A iluminação deverá ser visualmente perceptível.

A simulação deverá ser implementada inicialmente por lógica em C#, sem exigir conexão com um ESP32 físico.

# 10. INTERFACE DO USUÁRIO

A interface deverá ser simples, intuitiva e integrada ao laboratório 3D.

Elementos necessários:

- Botão de ajuda.
- Botão de validar montagem.
- Botão de executar simulação.
- Botão de reiniciar.
- Painel de instruções.
- Indicador de progresso.
- Mensagens de erro e sucesso.

O ambiente deverá priorizar a visualização da bancada e dos componentes.

Evitar excesso de elementos na tela.

# 11. ARQUITETURA E ORGANIZAÇÃO DO PROJETO

Organizar os scripts em módulos independentes.

Estrutura sugerida:

Assets/
  Scripts/
    Interaction/
      ObjectGrabber.cs
      ObjectMovement.cs
      ObjectRotation.cs

    Components/
      ComponentBase.cs
      ConnectionPoint.cs
      CableController.cs
      SnapPoint.cs

    Circuit/
      CircuitManager.cs
      CircuitValidator.cs
      ConnectionData.cs

    Simulation/
      TrafficLightController.cs
      LedController.cs

    Help/
      HelpManager.cs
      HelpStep.cs
      HelpHighlighter.cs

    ProceduralModels/
      ESP32Model.cs
      LEDModel.cs
      ResistorModel.cs
      BreadboardModel.cs
      TrafficLightModel.cs

    UI/
      InterfaceManager.cs
      ProgressManager.cs

Cada responsabilidade deverá ser implementada separadamente.

Evitar concentrar toda a lógica em um único script.

# 12. REQUISITOS TÉCNICOS

- Projeto desenvolvido no Unity Hub.
- Plataforma de destino: WebGL.
- Programação interna em C#.
- JavaScript somente para integrações específicas com o navegador.
- Modelos tridimensionais reais.
- Geometrias preferencialmente procedurais.
- Baixo consumo de memória.
- Poucas texturas pesadas.
- Materiais otimizados.
- Compatibilidade com navegadores modernos.
- Interface responsiva.
- Carregamento eficiente.

O projeto deverá ser desenvolvido inicialmente para execução em navegador com interação por mouse e teclado.

A arquitetura deverá permitir futura adaptação para controles de realidade virtual, caso seja necessário.

Não assumir que uma build WebGL comum já oferece suporte a um headset VR. O suporte a WebXR deverá ser avaliado separadamente.

# 13. ORDEM DE DESENVOLVIMENTO

O desenvolvimento deverá acontecer por etapas.

**Fase 1 — Ambiente 3D**
- Criar a bancada.
- Criar o ambiente.
- Implementar câmera e movimentação.
- Criar iluminação.

**Fase 2 — Modelagem**
- Modelar ESP32.
- Modelar LEDs.
- Modelar resistores.
- Modelar protoboard.
- Modelar cabos.
- Modelar estrutura do sinaleiro.

**Fase 3 — Interações**
- Selecionar objetos.
- Pegar e movimentar objetos.
- Rotacionar objetos.
- Criar encaixes.
- Implementar conexões.

**Fase 4 — Lógica**
- Criar identificação dos componentes.
- Implementar validação.
- Identificar erros.
- Liberar execução quando a montagem estiver correta.

**Fase 5 — Ajuda**
- Criar painel de instruções.
- Implementar etapas.
- Criar destaques visuais.
- Implementar navegação entre etapas.

**Fase 6 — Simulação**
- Implementar controle dos LEDs.
- Criar sequência do sinaleiro.
- Integrar a simulação à validação.

**Fase 7 — Otimização**
- Testar no navegador.
- Otimizar modelos.
- Corrigir problemas de desempenho.
- Verificar compatibilidade.

# 14. DIRETRIZES PARA A IA DE DESENVOLVIMENTO

Durante o desenvolvimento, seguir obrigatoriamente estas orientações:

1. Não implementar todo o projeto de uma única vez.
2. Desenvolver uma funcionalidade por vez.
3. Explicar a responsabilidade de cada script.
4. Não criar scripts duplicados com a mesma responsabilidade.
5. Priorizar código organizado, reutilizável e de fácil manutenção.
6. Não substituir objetos tridimensionais por imagens 2D.
7. Não utilizar funcionalidades que dependam exclusivamente do Unity Editor durante a execução no navegador.
8. Testar cada funcionalidade antes de avançar.
9. Não implementar funcionalidades complexas sem necessidade.
10. Manter compatibilidade com WebGL.
11. Não simular uma conexão elétrica real quando uma validação lógica for suficiente.
12. Preservar a possibilidade de adicionar novos componentes IoT futuramente.

**Critério de conclusão:** o projeto será considerado funcional quando o usuário conseguir montar o sinaleiro tridimensional, conectar corretamente seus componentes, receber orientação pelo sistema de ajuda, validar a montagem e executar a simulação dos LEDs no navegador.

# 15. ATUALIZAÇÃO: META QUEST 3 E PROGRAMAÇÃO DO ESP32

Esta seção registra decisões tomadas depois da especificação original. Onde ela diverge das seções anteriores, vale esta.

## 15.1. Plataforma

O laboratório passa a rodar também no **Meta Quest 3**, em realidade virtual, como app Android com OpenXR e os controles Touch. A versão para tela de computador (Editor e WebGL) continua funcionando com mouse e teclado. A seção 12, que previa só o navegador e dizia para avaliar o suporte a VR à parte, está superada para o Quest. O WebXR continua fora do escopo.

- Gatilho direito: pegar, soltar e apertar botões dos painéis. `A` e `B`: girar a peça. Analógico esquerdo: andar. Analógico direito: virar a visão em passos. `Y`: trazer o painel de montagem para perto.
- Na tela flutuante do VR ficam os controles da seção 10 (validar, ajuda, simulação, mensagens e progresso).
- O APK é gerado no GitHub Actions (`.github/workflows/build-quest-apk.yml`), sem precisar do módulo Android do Unity na máquina de desenvolvimento.

## 15.2. Cores dos cabos

Substitui a lista da seção 3.5. Cada sinal usa a cor do LED que aciona, igual à do disco do pino no ESP32 e à do terminal no sinaleiro: vermelho (GPIO 25), amarelo (GPIO 26), verde (GPIO 27) e preto (GND, dois cabos). São 5 cabos, sem cabo de alimentação positiva.

## 15.3. O ESP32 precisa ser programado

Complementa as seções 6 e 9. A placa chega **sem programa**. No computador da sala, o usuário escreve um programa Arduino reduzido (`pinMode`, `digitalWrite` e `delay`, em `setup()` e `loop()`), verifica e envia para a placa, que precisa estar na bancada. A simulação só é liberada com a montagem validada e um programa na placa, e os LEDs seguem o programa enviado. O exemplo "Carregar exemplo" reproduz a sequência da seção 9 (vermelho 5 s, verde 5 s, amarelo 2 s). O programa é montado com botões, sem digitar texto, e o verificador explica os erros em português. Veja `GUIA_PROGRAMACAO_ESP32.md`.
