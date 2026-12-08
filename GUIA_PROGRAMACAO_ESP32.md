# Guia: programando o ESP32 no computador do laboratório

No laboratório virtual, a placa ESP32 chega **sem programa**. Montar o circuito não basta: o sinaleiro só funciona depois que você escreve um programa e o envia para a placa, como faria numa bancada de verdade.

Este guia explica os conceitos que o computador do laboratório ensina e como usá-lo.

## A ideia em uma frase

O ESP32 é um pequeno computador. Ele não faz nada sozinho: segue uma lista de instruções que você escreve. Cada instrução manda o ESP32 mexer em um **pino** (GPIO), e os LEDs ligados a esses pinos acendem ou apagam.

## Os três comandos

O programa usa só três comandos da linguagem Arduino, a mesma usada em placas reais:

| Comando | O que faz |
|---|---|
| `pinMode(pino, OUTPUT)` | Diz que o pino é uma **saída**: o ESP32 vai mandar tensão por ele. Todo pino que acende um LED precisa ser saída. |
| `digitalWrite(pino, HIGH)` | Coloca **3,3 V** no pino (nível alto). O LED ligado ali acende. |
| `digitalWrite(pino, LOW)` | Coloca **0 V** no pino (nível baixo). O LED apaga. |
| `delay(tempo)` | **Espera** o tempo em milissegundos antes da próxima linha. 1000 ms é 1 segundo. |

`pinMode(pino, INPUT)` também existe: o pino vira uma **entrada** e o ESP32 só lê o que chega nele. Um LED ligado a uma entrada não acende.

## As duas partes do programa

- **`setup()`** roda **uma vez**, quando a placa liga. É o lugar de configurar os pinos com `pinMode`.
- **`loop()`** roda **de novo e de novo, para sempre**. É onde ficam o acender, o esperar e o apagar.

O `loop()` precisa de pelo menos um `delay()`. Sem ele, o ESP32 repetiria as linhas milhares de vezes por segundo e você não veria o LED mudar.

## O programa tem que combinar com os fios

O ponto central do exercício: **o pino que o programa usa é o pino onde o cabo está ligado**.

| Pino | Cabo | LED |
|---|---|---|
| GPIO 25 | vermelho | LED vermelho |
| GPIO 26 | amarelo | LED amarelo |
| GPIO 27 | verde | LED verde |

Se o programa acende o pino 4, mas nenhum cabo está no pino 4, nada acontece. O computador avisa quando você usa um pino sem nada ligado.

## Como usar o computador

O computador fica na mesa do fundo da sala, na parede da direita. A tela do monitor é o próprio painel de programação, desenhado sobre o vidro. No Quest, não precisa andar até lá: toque em **Computador** no topo do painel de montagem e você vai direto, de frente para a tela. Para voltar à bancada, toque em **Bancada**.
 da linha aparece à direita.
2. **Edite a linha** com a barra de botões embaixo do código:
   - **Pino -** e **Pino +** trocam o número do pino.
   - **IN/OUT** (em `pinMode`) troca entre `INPUT` e `OUTPUT`. **HIGH/LOW** (em `digitalWrite`) troca entre ligar e desligar.
   - **Tempo -** e **Tempo +** mudam o `delay` de 0,5 em 0,5 segundo (de 0,5 s a 10 s).
   - **Subir**, **Descer** e **Apagar** movem ou removem a linha.
3. **Acrescente linhas** com **+ pinMode**, **+ digitalWrite** e **+ delay**. A nova linha entra depois da selecionada.
4. **Verificar** confere o programa. Se houver erro, a mensagem diz qual é a linha e como corrigir. Se estiver certo, o painel mostra o que os LEDs vão fazer, por exemplo "vermelho 5 s, verde 5 s, amarelo 2 s, e repete".
5. **Enviar para o ESP32** guarda o programa na placa. Para isso a placa precisa estar **na bancada**, no lugar indicado. O envio também confere o programa antes.
6. Na bancada, depois de montar e **validar** o circuito, clique em **Executar simulação**.

Os botões **Carregar exemplo**, **Limpar** e **Apagar placa** servem para começar de um programa pronto, esvaziar o texto e apagar o que está na placa.

## Um bom caminho para aprender

1. Monte e valide o circuito.
1. **Selecione uma linha.** Aponte para ela e clique (no PC) ou aperte o gatilho (no Quest). A explicação
2. No computador, clique em **Carregar exemplo** e leia cada linha selecionando uma a uma.
3. **Verifique**, **envie** e execute a simulação.
4. Experimente mudar:
   - o tempo do vermelho para 3 segundos;
   - a ordem das cores;
   - dois LEDs acesos ao mesmo tempo;
   - um pino errado, para ver o aviso e o LED que não acende;
   - tirar um `pinMode`, para ver o erro que explica o que faltou.
5. Envie o novo programa. A simulação para sozinha quando você troca o programa, e você executa de novo para ver o resultado.

## Erros comuns e o que significam

| Mensagem | O que aconteceu |
|---|---|
| "o loop() está vazio" | Não há nenhuma linha no `loop()`. O ESP32 não faria nada depois de ligar. |
| "falta um delay()" | O `loop()` não espera em lugar nenhum. |
| "usa o pino X, mas ele não foi configurado antes" | Falta `pinMode(X, OUTPUT)` no `setup()`. |
| "o pino X está como INPUT" | Um pino de entrada não aceita `digitalWrite`. Troque para `OUTPUT`. |
| "o pino X não está ligado a nenhum LED" | O programa usa um pino onde não há cabo. Os LEDs estão nos pinos 25, 26 e 27. |
| "Nenhum LED chega a acender" | O programa está correto, mas nenhum LED recebe `HIGH`. |
| "A placa ESP32 não está conectada" | A placa ainda não está na bancada. Coloque-a na área indicada. |

## Limites do exercício

- O programa é uma lista de linhas, sem digitar texto, para funcionar também com os controles do Quest.
- Só existem `pinMode`, `digitalWrite` e `delay`. Não há variáveis, condições nem repetições dentro do programa.
- A simulação é lógica. Ela mostra o resultado esperado do programa, sem calcular grandezas elétricas e sem gravar numa placa física.
