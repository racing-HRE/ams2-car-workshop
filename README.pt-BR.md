# AMS2 Oficina de Carros

[English](README.md)

Protótipo de uma oficina de carros para o Automobilista 2: escolher um carro, ajustar alguns controles e correr com amigos. Este repositório tem a ideia e as telas. **Não há código nem download**, porque o protótipo altera arquivos do próprio jogo.

> Para ver mais detalhes ou receber o protótipo para teste, [abra uma issue](https://github.com/racing-HRE/ams2-car-workshop/issues).

## O que resolve

Criar um carro com ajustes próprios exige editar arquivos de física com dezenas de campos técnicos e instalar os mesmos arquivos em todos os PCs do lobby. A oficina reduz isso a uma tela com seis controles e um arquivo para enviar aos outros pilotos.

## Recursos

| Recurso | Descrição |
|---|---|
| **Cópia ou original** | Cria uma cópia do carro, com nome próprio na lista do jogo, ou altera o original |
| **Seis controles** | Potência, peso, altura do peso, peso na traseira, resistência do ar e aderência dos pneus, cada um com a descrição do efeito no carro |
| **Curva de potência** | Redesenhada a cada ajuste |
| **Várias configurações por carro** | Cada uma com a própria chave para ativar e desativar |
| **Enviar a amigos** | Gera um arquivo único que instala o carro com um botão |
| **Desfazer** | Devolve os arquivos originais do jogo |

## Como funciona, passo a passo

**1. Escolha um carro.** São os 536 do jogo, com busca e filtro por categoria. Cada cartão traz a classe, a potência e o peso.

![Escolhendo o carro](docs/img/escolher.png)

**2. Mexa nos controles.** Aqui, um Chevette vai de 113 para 226 hp e perde 50 kg. A marca em cada controle é o valor original, e o gráfico mostra a curva de potência original em cinza e a nova em azul. À esquerda, você escolhe entre criar uma cópia e alterar o original.

![Editando um Chevette: potência dobrada e peso menor](docs/img/editar.png)

**3. Ative, ou envie a amigos.** Cada configuração salva tem uma chave para pôr no jogo ou tirar. **Enviar a amigos** cria um arquivo só, com um botão para instalar.

![Configurações salvas, cada uma com a sua chave](docs/img/lista.png)

## Situação

- Alterar um carro original funcionou no jogo. A cópia, o lobby online e a aderência dos pneus ainda não foram testados na pista.
- Um carro copiado ocupa cerca de 2 MB, porque reaproveita o modelo 3D e os sons do original.

## Sugestões para o jogo base

1. **Carros personalizados em lobbies privados**: o anfitrião escolhe um carro, mexe em controles como estes e todos recebem os ajustes ao entrar. Seria um pequeno bloco de números enviado pelo anfitrião, sem arquivo para instalar.
2. **Escala de potência, peso e aderência por carro nas configurações do servidor**, visível para quem entra. O servidor dedicado já aceita arquivos de lastro, potência e arrasto; faltam uma tela e mostrar isso ao piloto.
3. **Um selo claro nos carros alterados** e nenhum tempo deles nas tabelas globais.
4. **Um lugar oficial para carros da comunidade**, com a conferência de que todos no lobby têm a mesma versão.

Assim as mudanças ficariam dentro das regras do próprio jogo: sem arquivo alterado, sem risco para as sessões ranqueadas e sem nada para desinstalar.

## Licença

Texto sob a licença [MIT](LICENSE). As imagens dos carros pertencem à Reiza Studios e aos fabricantes e aparecem aqui só para mostrar a ideia. Projeto da comunidade, sem ligação com a Reiza Studios.
