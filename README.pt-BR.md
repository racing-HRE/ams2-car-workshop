# AMS2 Oficina de Carros

[English](README.md)

Como poderia ser uma oficina de carros dentro do Automobilista 2: escolher um carro, mexer em alguns controles e correr com os amigos. Este repositório tem só a ideia, as telas e o que aprendi. **Não há código nem download**, porque o protótipo altera arquivos do próprio jogo.

> **Tem interesse?** O protótipo já altera carros originais no jogo. Posso mostrar em detalhes e enviar para teste, principalmente se você for da Reiza. [Abra uma issue](https://github.com/racing-HRE/ams2-car-workshop/issues) e a gente conversa.

## O problema

Um grupo de amigos queria correr com um carro diferente, por diversão, como um Chevette de 226 hp. Hoje isso exige editar arquivos de física com dezenas de campos técnicos, e todo mundo no lobby precisa copiar os mesmos arquivos para o lugar certo. No meu grupo há gente com mais de 60 anos e gente com PC modesto, e ninguém deveria ficar de fora por isso.

## A solução

Reduzir tudo a escolher um carro, mexer em seis controles e apertar um botão, para quem cria e para quem recebe.

## Como construí

Um programa de Windows lê os carros do jogo instalado e mostra os valores que importam, cada um com uma frase sobre o que muda. Quando uma configuração é ativada, ele grava os valores novos no jogo; quando é desativada, devolve os arquivos originais. Para os amigos, ele cria um arquivo pequeno que faz o mesmo com um botão.

O difícil foi devolver tudo exatamente como estava. A primeira versão congelava o jogo ao selecionar o carro, porque o jogo exige os arquivos numa certa ordem; a seguinte respeitou essa ordem e funcionou.

## O que ele faz

| O quê | Por quê |
|---|---|
| **Criar uma cópia** de um carro, com nome próprio na lista do jogo, ou **alterar o original** | Um grupo de amigos queria um Chevette de 226 hp por diversão, sem perder o normal |
| **Seis controles em linguagem simples**: potência, peso, altura do peso, peso na traseira, resistência do ar e aderência dos pneus. Cada um diz o que muda no carro | Editar arquivos de física exige aprender dezenas de campos técnicos. No meu grupo há gente com mais de 60 anos e gente com PC modesto |
| **Curva de potência** redesenhada enquanto você mexe | Dá para ver o resultado antes de ir para a pista |
| **Várias configurações por carro**, ligadas e desligadas numa chave | Para ter à mão o "Opala leve" e o "Opala para iniciantes" |
| **Enviar a amigos**: um arquivo, um botão | Todo mundo no lobby precisa ter o mesmo carro, e ninguém pode ficar de fora por não saber onde copiar um arquivo |
| **Desfazer tudo** | O jogo volta a ficar exatamente como estava |

## Como funciona, passo a passo

**1. Escolha um carro.** São os 536 do jogo, com busca e filtro por categoria. Cada cartão traz a classe, a potência e o peso.

![Escolhendo o carro](docs/img/escolher.png)

**2. Mexa nos controles.** Aqui, um Chevette vai de 113 para 226 hp e perde 50 kg. A marca em cada controle é o valor original, e o gráfico mostra a curva de potência original em cinza e a nova em azul. À esquerda, você escolhe entre criar uma cópia e alterar o original.

![Editando um Chevette: potência dobrada e peso menor](docs/img/editar.png)

**3. Ative, ou envie a amigos.** Cada configuração salva tem uma chave para pôr no jogo ou tirar. **Enviar a amigos** cria um arquivo só, com um botão para instalar.

![Configurações salvas, cada uma com a sua chave](docs/img/lista.png)

## O que aprendi

- Alterar um carro original funcionou no jogo. A cópia, o lobby online e a aderência dos pneus ainda não foram testados na pista.
- Um carro copiado ocupa cerca de 2 MB, porque reaproveita o modelo 3D e os sons do original.

## O que a Reiza poderia levar para o jogo base

1. **Carros personalizados em lobbies privados**: o anfitrião escolhe um carro, mexe em controles como estes e todos recebem os ajustes ao entrar. Seria um pequeno bloco de números enviado pelo anfitrião, sem arquivo para instalar.
2. **Escala de potência, peso e aderência por carro nas configurações do servidor**, visível para quem entra. O servidor dedicado já aceita arquivos de lastro, potência e arrasto; faltam uma tela e mostrar isso ao piloto.
3. **Um selo claro nos carros alterados** e nenhum tempo deles nas tabelas globais.
4. **Um lugar oficial para carros da comunidade**, com a conferência de que todos no lobby têm a mesma versão.

Assim as mudanças ficariam dentro das regras do próprio jogo: sem arquivo alterado, sem risco para as sessões ranqueadas e sem nada para desinstalar.

## Fale comigo

A ideia é minha, pensada para o meu grupo de amigos, e eu gostaria de ajudar a levar algo assim para o jogo: explicar o que cada ajuste muda no carro, mostrar o que deu errado e adaptar as telas. Para ver mais ou receber o protótipo para teste, [abra uma issue](https://github.com/racing-HRE/ams2-car-workshop/issues) em português ou inglês.

## Licença

Texto sob a licença [MIT](LICENSE). As imagens dos carros pertencem à Reiza Studios e aos fabricantes e aparecem aqui só para mostrar a ideia. Projeto da comunidade, sem ligação com a Reiza Studios.
