# AMS2 Oficina de Carros

[English](README.md)

Como poderia ser uma oficina de carros dentro do Automobilista 2: escolher um carro, mexer em alguns controles e correr com os amigos. Este repositório tem só a ideia, as telas e o que aprendi. **Não há código nem download**, porque o protótipo altera arquivos do próprio jogo.

> **Tem interesse?** O protótipo já altera carros originais no jogo. Posso mostrar em detalhes e enviar para teste, principalmente se você for da Reiza. [Abra uma issue](https://github.com/racing-HRE/ams2-car-workshop/issues) e a gente conversa.

![Editando um carro](docs/img/editar.png)

## O que fiz e por quê

| O quê | Por quê |
|---|---|
| **Criar uma cópia** de um carro, com nome próprio na lista do jogo, ou **alterar o original** | Um grupo de amigos queria um Chevette de 226 hp por diversão, sem perder o normal |
| **Seis controles em linguagem simples**: potência, peso, altura do peso, peso na traseira, resistência do ar e aderência dos pneus. Cada um diz o que muda no carro | Editar arquivos de física exige aprender dezenas de campos técnicos. No meu grupo há gente com mais de 60 anos e gente com PC modesto |
| **Curva de potência** redesenhada enquanto você mexe | Dá para ver o resultado antes de ir para a pista |
| **Várias configurações por carro**, ligadas e desligadas numa chave | Para ter à mão o "Opala leve" e o "Opala para iniciantes" |
| **Enviar a amigos**: um arquivo, um botão | Todo mundo no lobby precisa ter o mesmo carro, e ninguém pode ficar de fora por não saber onde copiar um arquivo |
| **Desfazer tudo** | O jogo volta a ficar exatamente como estava |

![Configurações salvas](docs/img/lista.png)

![Escolhendo o carro](docs/img/escolher.png)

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
