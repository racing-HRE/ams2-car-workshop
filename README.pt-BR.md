# AMS2 Oficina de Carros

[English](README.md)

Uma oficina de carros para o Automobilista 2: escolher um carro, ajustar alguns controles e correr com amigos. Ela altera arquivos do próprio jogo e consegue devolver os originais.

**[Baixar o CarWorkshop.exe](https://github.com/racing-HRE/ams2-car-workshop/releases/latest/download/CarWorkshop.exe)** e ler o **[manual de uso (PDF, em inglês)](docs/USER-MANUAL.pdf)**.

Não precisa instalar: feche o AMS2 e abra o arquivo. O Windows pode avisar que protegeu o PC, porque o arquivo não é assinado. Para abrir, clique em **Mais informações** e depois em **Executar assim mesmo**.

> Dúvidas ou problemas: [abra uma issue](https://github.com/racing-HRE/ams2-car-workshop/issues).

## O que resolve

Criar um carro com ajustes próprios exige editar arquivos de física com dezenas de campos técnicos e instalar os mesmos arquivos em todos os PCs do lobby. A oficina reduz isso a uma tela com oito controles e um arquivo para enviar aos outros pilotos.

## Recursos

| Recurso | Descrição |
|---|---|
| **Cópia ou original** | Cria uma cópia do carro, com nome próprio na lista do jogo, ou altera o original |
| **Oito controles** | Potência, peso, altura do centro de gravidade, peso na traseira, resistência do ar, aderência dos pneus, força do freio e pressão do ar, cada um com a descrição do efeito no carro |
| **Curva de potência** | Redesenhada a cada ajuste |
| **Várias configurações por carro** | Cada uma com a própria chave para ativar e desativar, numa lista com busca e filtros |
| **Enviar a amigos** | Gera um arquivo único que instala o carro com um botão |
| **Desfazer** | Devolve os arquivos originais do jogo |

## Como funciona, passo a passo

As telas do programa são em inglês.

**1. Escolha um carro.** São todos os do jogo, com busca e filtro por classe. Cada cartão traz a classe, a potência e o peso.

![Escolhendo o carro](docs/manual-images/choose.png)

**2. Mexa nos controles.** Aqui, um Porsche 992 GT3 R vai de 521 para 729 hp e perde 90 kg, com mais aderência, força do freio e pressão do ar. A marca em cada controle é o valor original, e o gráfico mostra a curva de potência original em cinza e a nova em azul.

![Editando um Porsche 992 GT3 R](docs/manual-images/edit.png)

**3. Ative, ou envie a amigos.** Cada configuração salva tem uma chave para pôr no jogo ou tirar. **Send to friends** (enviar a amigos) cria um arquivo só, com um botão para instalar.

![Configurações salvas, cada uma com a sua chave](docs/manual-images/list.png)

## Situação

- Testado no jogo: originais alterados, carros copiados, aderência dos pneus, força do freio, pressão do ar e lobby online.
- Um carro copiado ocupa cerca de 2 MB, porque reaproveita o modelo 3D e os sons do original.

## Como compilar

Para criar o programa a partir do código, basta o Windows 10 ou 11: o script usa o compilador C# que já vem no Windows.

1. Baixe ou clone este repositório.
2. No PowerShell, rode `.\build.ps1`. Ele cria o `CarWorkshop.exe`.

## Código

O código e os comentários estão em inglês.

| Caminho | Conteúdo |
|---|---|
| `src/Program.cs` | Servidor local, a janela que os amigos veem e o início do programa |
| `src/Game.cs` | Acha o jogo, lista os carros, cria cópias e altera originais |
| `src/Physics.cs` | Arquivos de chassi e motor: potência, peso, arrasto, freios e pressão do ar |
| `src/Tires.cs` | `tire.bin`, onde fica a aderência dos pneus |
| `src/Package.cs` | Lê e grava os pacotes `.bff` do jogo |
| `src/PackageKeys.cs` | As chaves dos pacotes `.bff`, publicadas pelo PCarsTools |
| `src/SavedFormat.cs` | Nomes usados nos arquivos salvos. Estão em português desde a primeira versão e continuam assim para as configurações existentes funcionarem |
| `web/` | A tela do programa |
| `tests/` | Testes. Rodam numa cópia da pasta do jogo, nunca na de verdade |
| `docs/` | Manual de uso e o script que gera o PDF |

## Sugestões para o jogo base

1. **Carros personalizados em lobbies privados**: o anfitrião escolhe um carro, mexe em controles como estes e todos recebem os ajustes ao entrar. Seria um pequeno bloco de números enviado pelo anfitrião, sem arquivo para instalar.
2. **Escala de potência, peso e aderência por carro nas configurações do servidor**, visível para quem entra. O servidor dedicado já aceita arquivos de lastro, potência e arrasto; faltam uma tela e mostrar isso ao piloto.
3. **Um selo claro nos carros alterados** e nenhum tempo deles nas tabelas globais.
4. **Um lugar oficial para carros da comunidade**, com a conferência de que todos no lobby têm a mesma versão.

Assim as mudanças ficariam dentro das regras do próprio jogo: sem arquivo alterado, sem risco para as sessões ranqueadas e sem nada para desinstalar.

## Licença

Código e texto sob a licença [MIT](LICENSE). O formato e as chaves dos pacotes vêm do PCarsTools ([licença](THIRD-PARTY.md)). As imagens dos carros pertencem à Reiza Studios e aos fabricantes e aparecem aqui só para mostrar o programa. Projeto da comunidade, sem ligação com a Reiza Studios.
