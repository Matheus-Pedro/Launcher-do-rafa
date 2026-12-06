# Novidades do Launcher do Rafa

<!--
Como usar: anote cada mudança na seção "Próxima versão", em português simples, uma por linha começando com "- ".
O publicar.cmd usa essa seção nas notas da release, troca o título dela pelo número publicado e abre uma
seção nova vazia. O launcher leva este arquivo dentro dele e mostra "O QUE MUDOU" na primeira vez que abre
numa versão nova (e quando clicam no número da versão, lá em cima).
-->

## Próxima versão

## v3.1.20 · 06/12/2026

- 💜 PayPal is now available for international donations in USD! Click the heart to support the project through PayPal in your browser. The launcher stays free for everyone.
- 🌎 O aviso da caixinha agora destaca o PayPal nos idiomas estrangeiros, com o botão DOAR COM PAYPAL, quando o servidor confirma que ele está habilitado.

- 🆕 Whiplash v2.0 para AMD e NVIDIA: comandos e opções de abertura adaptados à versão nova. O NVIDIA best usa F10 para a imagem e F9 para o desempenho; os shaders dele são montados ao jogar.
- ↩️ O Whiplash anterior continua em VERSÕES. A v2 instala em uma pasta separada, guarda o próprio cache e copia os saves e o armazenamento da versão antiga na primeira abertura, sem sobrescrever progresso já existente na v2.
- 🛡️ Limpar o cache do Whiplash NVIDIA agora afeta só o cache, preservando saves, configurações e arquivos do DLSS.

## v3.1.18 · 05/12/2026

- 🆕 Donnie 0.2.2 e Donnie AMD 0.2.2: o jogo não fecha mais sozinho enquanto os shaders estão sendo feitos (o vigia do jogo achava que era trava), e não para mais por volta dos 15 segundos quando o Windows não entrega a saída de som.
- 🎥 Donnie e Donnie AMD: primeira pessoa no F6 (a câmera do próprio jogo, a pé e no carro). F6 de novo volta.
- 🗺️ Donnie: mouse no mapa. O cursor segue o mouse, o clique põe o marcador, arrastar move o mapa, a rodinha dá zoom e o botão direito volta.
- 👕 LDR Menu: Roupas salvas, em Jogador > Personagem. "Salvar o que estou vestindo" guarda o seu visual inteiro com um nome (até 30), e depois é só escolher para vestir de novo, inclusive em outro dia de jogo. "Vestir de novo" desfaz a troca.
- 🚗 LDR Menu: Minha garagem, em Veículo. Salve o carro em que você está com a pintura e as peças, e crie ele de novo igualzinho quando quiser. No mesmo lugar: pneus à prova de bala, visual aleatório e entrar no veículo mais perto.
- 🛡️ LDR Menu: no Jogador, dinheiro (de $1.000 a $1.000.000), coletes, "polícia ignora meus crimes" e até 4 guarda-costas armados que seguem você, entram no carro junto e lutam do seu lado.
- 🌦️ LDR Menu: no Mundo, velocidade do jogo (até 10%), velocidade do relógio (até uma hora por minuto), chuva, neve, menos trânsito, apagar incêndios e câmera livre para fotos (também no Shift+F5).
- 🗺️ LDR Menu: Teleporte > Marcar no mapa põe um lugar pronto ou salvo no seu mapa, com a rota, e o Shift+F4 leva você ao waypoint sem abrir o menu.
- 🩹 LDR Menu: criar um veículo que o jogo ainda não tinha carregado às vezes não criava nada e mesmo assim dizia "criado". Agora ele espera o modelo carregar e cria.
- Os itens do LDR Menu valem a partir da próxima versão do mod menu.

## v3.1.17 · 05/12/2026

- 🩹 larp NVIDIA: em alguns drivers da NVIDIA (os 616, e algumas RTX 5060), um shader de sombra que vem com o larp enche a memória do PC ao ser montado, e o jogo caía com "O Windows ficou sem memória" (um problema conhecido do larp). Agora o launcher abre sem esse shader nos drivers antes do 621 e depois de uma queda assim, e explica o que aconteceu. Dá para escolher em CONFIGURAR > DRIVER ("Shader de sombra do larp").
- ⚠️ larp AMD: nas Radeon RX 6000 (RDNA 2) ele ainda fecha ao entrar no mundo (problema conhecido do larp, ainda aberto pelos autores). O launcher agora avisa isso na verificação do PC e depois da queda, e indica o VIctory AMD ou o Donnie AMD para essas placas.

## v3.1.16 · 05/12/2026

- 🩹 larp e larp AMD: o launcher não reconhecia o larp.exe como o jogo. A janela do jogo não vinha para a frente (teclado e controle podiam não responder), o botão ficava em CARREGANDO, FECHAR O JOGO não fechava, e depois de 10 minutos o launcher dizia "O jogo não abriu" com o jogo aberto. Agora o larp conta como jogo desde o JOGAR, como os outros ports.
- 🩹 larp: se o game_scarlett_master.exe da pasta do jogo for de 32 bits (o instalador ou o atalho de um repack no lugar do jogo), o launcher procura o jogo de verdade nas subpastas e nas pastas ao lado e abre o larp com ele. Se o jogo não estiver no PC, avisa antes de abrir, em vez do erro "expected PE32+, found Pe32".
- 🎮 larp: fica claro que os gráficos dele se ajustam dentro do jogo, no F10 (DLSS ou FSR, geração de quadros, Reflex, idioma), e não em CONFIGURAR como nos outros ports. Aparece no topo de CONFIGURAR, na tela do port, no "jogo aberto" e no cartão LRafa por cima do jogo.

## v3.1.15 · 05/12/2026

- 🆕 Dois ports novos em MAIS PORTS: larp (NVIDIA) e larp AMD, a versão da comunidade do larp da CNF. Roda o jogo com DLSS ou FSR, geração de quadros e Reflex, tudo no menu F10 dentro do jogo; console, limite de fps, memória para texturas, HDR e câmera no mouse 1:1 ficam em CONFIGURAR, e o MOD MENU (LDR Menu) funciona nos dois. Na NVIDIA, o launcher oferece o ajuste de "shader heap" do driver que evita o travamento 0x887A0005: o Windows pede permissão de administrador uma vez, e dá para desligar em CONFIGURAR. Os dois estão em teste
- 🐧 Linux: o JOGAR do VIctory xmem voltou a abrir o jogo. Com "Abrir os ports sem janela preta" ligado (o padrão), o launcher tentava abrir o jogo pelo cmd.exe, que só existe no Windows, e dava erro. No Linux ele agora abre o jogo direto.
- 🇮🇷 Idioma novo: persa (فارسی), em Configurações > Idioma, e automático para quem tem o Windows em persa. O launcher inteiro foi traduzido e fica da direita para a esquerda, com uma fonte que tem as letras persas. Na primeira vez em persa aparece uma mensagem curta de boas-vindas.

## v3.1.14 · 05/12/2026

- 🆕 Port novo: Belobug, em MAIS PORTS. É um fork do VIctory feito numa AMD RX 7900 XTX, que muda o jeito do jogo desenhar para funcionar como um jogo de PC (uns 22 fps na rua). Tem FSR 4K, ray tracing, os patches de desempenho dele e teclado e mouse estilo GTA V, tudo em CONFIGURAR. Pede 64 GB de RAM por enquanto. O repositório dele saiu do GitHub: o launcher compila a partir de uma cópia guardada e mantém um backup do código.
- Victory NVIDIA: o código dele continua guardado aqui, inteiro, e o launcher compila a última versão que o autor deixou (mais nova que a última release dele, com o trabalho de texturas e memória de vídeo). Ela aparece em VERSÕES como versão de teste; quem não escolher continua na de sempre. O autor parou o Victory NVIDIA e seguiu no Darner, que também está no launcher.

## v3.1.13 · 05/12/2026

- 🌎 Caixinha de Natal: quem usa o launcher em inglês, espanhol ou russo agora pode ajudar pelo PayPal, em dólar, com a conta PayPal ou com cartão, sem criar conta. O PayPal abre no navegador, e o launcher agradece quando o pagamento cai e libera o recado no mural, igual ao Pix. Em português continua o Pix de sempre.

## v3.1.12 · 04/12/2026

- ↩️ VIctory AMD de volta a como era na v3.1.7. A "imagem de antes" da v3.1.10 (Qualidade do FSR em 720p e detalhe do mundo Alto) deixou o port mais pesado, e na v3.1.8 o launcher tinha passado a tratar a preparação dos shaders dele de outro jeito. Agora as duas coisas voltam a ser como eram: na primeira vez que você jogar, quem recebeu o Qualidade e o detalhe Alto volta para o padrão de antes (Desempenho), e os presets do CONFIGURAR voltam a ser os da v3.1.7.

## v3.1.11 · 04/12/2026

- 🧠 O launcher usa bem menos RAM: parado, ele devolve ao Windows a memória que sobrou de abrir. Ele faz isso uma vez logo depois de abrir e de novo sempre que fica minimizado, escondido perto do relógio ou 1 minuto com outra janela na frente. Num PC de teste caiu de uns 400 MB para uns 75 MB, sem mudar nada na tela. A RAM livre fica para o jogo, e falta de RAM é a queda mais comum nos PCs de 16 GB.
- Leila v2: o launcher abre a versão nova do Leila (o motor próprio dele, que agora roda também em placas AMD, com o FSR e a geração de quadros do FSR). Ganhou a qualidade gráfica Mínima. Quem está na v1 continua jogando normalmente.
- Versões novas dos ports chegam mais rápido: o servidor agora garante que o backup e a compilação de cada port rodem de hora em hora (o agendamento do GitHub pulava a maioria dos horários, e foi assim que o Leila v2 demorou a aparecer). O ReVIctory passa a pegar a versão que o autor publica.
- Vídeos dos ports: se você pagou o Pix de R$ 1 e o envio do vídeo falhou (ou o launcher fechou antes de enviar), o Pix fica guardado e o próximo envio usa ele, sem cobrar de novo, mesmo depois de reabrir o launcher.
- 💌 O mural mostra todos os recados de quem ajudou, não só os 30 mais novos.

## v3.1.10 · 04/12/2026

- 🖼️ VIctory AMD com a imagem de antes. As versões novas dele mudaram dois padrões sem avisar: o detalhe do mundo passou a vir em Desempenho (prédios, árvores e chão perdem detalhe mais perto) e, no Series S, a imagem passou a sair de 540p em vez dos 720p do próprio jogo. Para quem estava no padrão, o launcher volta uma vez para Qualidade e detalhe Alto, como era. O CONFIGURAR ganhou o Detalhe do mundo, e o preset Desempenho continua com os dois em Desempenho para quem quer mais FPS.

- 🩺 Quando o Donnie para logo no começo porque os arquivos .rpf do jogo estão estragados ou faltando, o launcher agora mostra isso e o que fazer, em vez de "fechou rapidinho".

## v3.1.9 · 04/12/2026

- 🧠 Port novo: Turing (em teste), feito para placas NVIDIA RTX 20 de 6 GB e PCs de 16 GB de RAM: o launcher já liga sozinho os ajustes que o autor mediu numa RTX 2060 e começa no Series S com DLSS Desempenho, como ele joga. Ele precisa de bastante memória virtual: 32 GB num SSD (a conferência do PC mostra como ajustar). Tem DLSS, geração de quadros do FSR 3, a correção dos rostos no CONFIGURAR e o MOD MENU (LDR Menu), como os outros. Por segurança, o launcher compila o programa a partir do código publicado por eles.

## v3.1.8 · 04/12/2026

- 🧩 Port novo: MiniVI (em teste), feito para placas de vídeo de 8 GB e PCs de 16 a 32 GB de RAM, NVIDIA e AMD: ele se ajusta sozinho à memória da placa, e no CONFIGURAR tem presets para placas de 8 GB e de 10 GB ou mais. Nas RTX tem DLSS e geração de quadros de 2x a 6x, e tem o menu F1 e o MOD MENU (LDR Menu), como os outros. Por segurança, o launcher compila o programa a partir do código publicado por eles, em vez de usar o que vem pronto.

- 📊 VIctory AMD: as quedas agora contam nos números de compatibilidade. Ele grava a queda num arquivo à parte (crashes.log), que o launcher não lia, e muitas partidas que caíram entravam como "ok". Agora ele é medido do mesmo jeito que o Donnie AMD e os outros ports, então a porcentagem de quedas do VIctory AMD vai subir: é a medição ficando certa, não o port piorando.

- 🧪 Donnie: o launcher não sugere mais trocar para uma versão antiga ("Muita gente está caindo... USAR A v0.1.1", "Mais estável", e o aviso do mod menu). A comparação enganava: até a v0.1.5 o Donnie não registrava as quedas no log da partida, então as versões antigas pareciam cair menos só porque as quedas não eram contadas. Quem quiser voltar ainda pode, em VERSÕES.

- ⏳ VIctory AMD e Donnie AMD: enquanto eles preparam os shaders antes de abrir o jogo, o launcher agora mostra "Preparando antes de abrir o jogo", com a etapa e quanto falta. Antes ele dizia "O jogo está aberto" durante a preparação, que leva vários minutos depois de trocar de versão ou de driver, e muita gente fechava achando que tinha travado.

## v3.1.7 · 04/12/2026

- 🏖️ Port novo: SandBar (em teste), para placas NVIDIA RTX 30 ou mais novas com Resizable BAR ligada e Windows 11 24H2: ele põe a memória do jogo direto na placa de vídeo, em vez de copiar a cada quadro. Sem isso ele roda igual, só um pouco mais lento. Tem DLSS, geração de quadros e o menu F1, e dá para ligar o MOD MENU (LDR Menu) nele, como nos outros. Por segurança, o launcher compila o programa a partir do código publicado por eles, em vez de usar o que vem pronto no zip deles.

- ⚡ Geração de quadros: nas placas que não fazem a do DLSS (RTX 20 e 30, GTX e AMD), o launcher agora troca sozinho para a do FSR 3 (2x) antes de abrir o Victory NVIDIA, o sixmoon, o Donnie, o Darner e o SandBar. Antes, com "DLSS" escolhido, ela ficava desligada e o FPS continuava nativo.

- 🗂️ Quando um arquivo .rpf do jogo está corrompido (todo port cai no mesmo carregamento), o launcher agora diz qual é o arquivo para copiar de novo.

- 🗄️ Lista da esquerda mais simples: todos os ports ficam em PRINCIPAIS, e o botão direito tem uma opção só, Arquivar. O port arquivado vai para ARQUIVADOS (recolhido, um clique mostra), e Desarquivar traz de volta. Some o fixar, o mandar para MAIS PORTS e o mais/menos ports. Antes, fixar um port puxava outro junto para PRINCIPAIS (fixar o Victory NVIDIA trazia o Whiplash NVIDIA). Quem já tinha mandado algum port para MAIS PORTS encontra ele em ARQUIVADOS.

## v3.1.6 · 04/12/2026

- 📋 Lista da esquerda: PRINCIPAIS agora traz os ports que mais gente joga (PCs nos últimos 14 dias), na ordem que junta jogadores e estabilidade; port instável continua de fora. Com o botão direito num port dá para fixar ele em PRINCIPAIS, mandar para MAIS PORTS, pôr mais ou menos ports em PRINCIPAIS e voltar ao automático. O Donnie continua no mesmo lugar, no topo.

- 🧠 Donnie AMD: quando o jogo cai porque a memória da placa de vídeo encheu (ou o Windows ficou sem memória, ou a placa parou), o launcher agora explica o motivo e oferece o preset mais leve. Antes essas quedas apareciam só como "o jogo caiu", sem explicação: foram 30 em 27 PCs nos últimos dias.

- 🎬 Vídeos: o player agora enche o quadro todo, maximizado ou em tela cheia. Antes ele ficava menor, no canto de cima, com uma borda preta à direita e embaixo (maior quanto maior a tela): o tamanho do vídeo não acompanhava a ampliação do launcher.

## v3.1.5 · 04/12/2026

- 🎬 Vídeos: com o launcher em tela cheia, o vídeo agora ocupa o quadro todo. Antes ele ficava menor, no canto de cima, com uma borda preta à direita e embaixo.

## v3.1.4 · 04/12/2026

- 🦊 foxhound: escolher a versão mais nova (como a 0.8.3.5) em VERSÕES agora instala ela, com o perfil do título que o launcher já põe. Antes o launcher continuava na 0.8.2.

- 🎬 Vídeos: o player agora fica sempre do tamanho do quadro, com o launcher maximizado, em tela cheia ou com a escala do Windows em 125% ou mais. Antes sobrava uma faixa preta à direita e embaixo.

- 📊 Quando o Donnie ou o sixmoon fecham com "a host command list did not close" (um comando que a placa de vídeo recusou), o launcher agora conta como queda e explica o que é. Antes a partida aparecia como "ok", e essas quedas não chegavam ao painel.

## v3.1.3 · 04/12/2026

- 🦊 foxhound: o launcher agora monta o perfil do título (com a liberação da equipe do foxhound) e instala sozinho, com o hash do seu próprio jogo. A 0.8.2, que funciona e tem tudo dentro, continua o padrão; quem quiser as versões novas escolhe em VERSÕES, e elas já encontram o perfil (1440p, DLSS, FSR, geração de quadros e as texturas certas). Esse perfil ainda está em teste.

## v3.1.2 · 04/12/2026

- 🦊 foxhound: da 0.8.3 em diante ele precisa do "perfil do título" (profile.toml e bcpack-tables.bin), que a equipe dele distribui à parte, e eles apagaram as versões de antes. Quem não tem o perfil agora fica na 0.8.2, guardada no backup do launcher, que já tem tudo dentro (1440p, DLSS, FSR, geração de quadros e as texturas certas): o launcher instala e fixa ela sozinho. Quem tem o perfil continua na mais nova, e dá para trocar a qualquer momento em VERSÕES.

- 🧠 Donnie: "Economizar memória" no CONFIGURAR agora tem Automático (o padrão do Donnie 0.1.9, que escolhe pelo seu PC), Desligado, Baixo, Médio e Alto.

- 🖱️ Botão direito num port da lista da esquerda abre as mesmas opções dos três pontinhos da biblioteca: parar ou voltar a atualizar sozinho, voltar para a versão de antes, escolher a versão, abrir a pasta do port e desinstalar.

- 🔌 Port que ainda não tem nenhuma versão publicada (como um port novo logo que entra no launcher) agora mostra "ainda não tem versão publicada", em vez de "Não foi possível conectar ao GitHub. Verifique sua internet.".

## v3.1.1 · 04/12/2026

- 🐺 Port novo: Old Wolf (em teste, em MAIS PORTS), feito para placas sem mesh shaders, como a AMD RX 580 8 GB (10 a 18 fps; pede 32 GB de RAM). Por segurança, o launcher compila o programa a partir do código publicado por eles, em vez de usar o que vem pronto no zip deles. Em placas sem mesh shaders, o launcher agora indica o Old Wolf em vez de dizer só que a placa não roda. Os primeiros 10 a 20 minutos são lentos, enquanto ele monta os gráficos.

- 🎮 LDR Menu agora também no ReVIctory e no Old Wolf: é só ligar o MOD MENU, como nos outros ports.

- 🧩 Pré-compilar do Darner (e dos outros ports): o launcher não diz mais "sua placa não tem mesh shaders" para placas que têm (como a RTX 5050). Ele confundia linhas normais do pré-compilar que só citam "mesh shader" com falta de suporte. E se um port disser que falta mesh shaders numa placa que o launcher conferiu que tem, o aviso agora explica que ele pode ter usado outra placa do PC (a integrada, em notebooks) e pede um report com o log.

- 🗂️ Lista de ports e biblioteca organizadas: o Donnie no topo, depois PRINCIPAIS (os 5 ports mais jogados e estáveis, pelos dados de quem joga pelo launcher) e, recolhido, MAIS PORTS (família VIctory) com o resto. Um clique em MAIS PORTS mostra ou esconde, na lista e na biblioteca, e o launcher lembra da sua escolha. Os ports que você já usou continuam na frente da biblioteca.

- 📍 LDR Menu: Teleporte > Lugares prontos, com 17 lugares de Key Lento a um clique (casa do Jason, lojas, oficina, salão, tatuagem, lojas de roupa, bar e mais; a lista vem do WelcomeToVice), e "Subir 3 m" para sair de um buraco ou de dentro de algo. Se o chão de um lugar longe ainda não tiver carregado e você atravessar, o menu põe você de volta lá em cima. Vale a partir da próxima versão do mod menu.

## v3.1.0 · 04/12/2026

- 📊 Donnie AMD, VIctory AMD e jaxe NVIDIA: o launcher agora lê o FPS desses ports (eles escrevem no título da janela de outro jeito). Com isso eles passam a ter FPS nas estatísticas, como os outros, e ajudam a gente a otimizar.

## v3.0.100 · 04/12/2026

- 🧹 O VIctory xmem, que só roda no Linux, não aparece mais na lista de ports do Windows (tinha voltado a aparecer com o filtro de placa da 3.0.98).

## v3.0.99 · 04/12/2026

- ⭐ O Donnie (NVIDIA e AMD) agora fica sempre no topo da lista de ports da esquerda, seja qual for o filtro de placa (TODOS, NVIDIA ou AMD).

- 📥 Port que você ainda não instalou não baixa mais sozinho: dá para abrir a página dele e olhar tudo com calma, e ele só baixa quando você clica em INSTALAR. As atualizações dos ports que você já tem continuam automáticas, porque é por elas que chegam as correções.

## v3.0.98 · 04/12/2026

- 🧭 Lista de ports da esquerda com filtro: clique em TODOS, ao lado de SEUS PORTS, para ver só os ports da sua placa (NVIDIA ou AMD). O port aberto fica sempre à vista, e a biblioteca continua com todos.

- 🎮 Controle de PlayStation: nos ports que só leem controle de Xbox (VIctory AMD, Donnie AMD, jaxe NVIDIA, foxhound, mandy, ReVIctory, ScarlettPort e Whiplash) o launcher agora avisa que o DualSense não funciona direto e explica como usar (DS4Windows ou Steam Input), em vez de mostrar "DualSense ✓".

- 🛠️ VIctory AMD, Donnie AMD e jaxe NVIDIA: com o arquivo MicrosoftGame.Config da pasta do jogo faltando ou vazio, o launcher agora explica o que fazer, em vez de o port abrir uma janela de erro em inglês.

- 👻 Quando o port fica aberto escondido, sem janela (travou ao abrir), o launcher agora avisa e lembra do botão FECHAR O JOGO, em vez de só dizer "O jogo está aberto".

## v3.0.97 · 03/12/2026

- ⌨️ Donnie: as teclas do teclado e mouse agora se trocam no launcher também (TECLAS, na página do Donnie), além do F1 dentro do jogo. O botão PADRÃO volta para as teclas do Donnie.

- 🎬 VÍDEOS DA COMUNIDADE: o player agora ocupa o quadro todo também em telas com escala do Windows acima de 100% (110%, 125%, 150%). Antes, nesses PCs, o vídeo ficava menor e sobrava uma faixa preta à direita e embaixo.

## v3.0.96 · 03/12/2026

- 🟢 A saúde dos ports agora aparece igual na lista da esquerda e na biblioteca: a mesma cor e o mesmo texto ("Estável · 90% sem cair"). Antes a lista mostrava quase todos em amarelo enquanto a biblioteca dizia "Pronto para jogar"; o amarelo agora começa em 15% de quedas, e o vermelho em 25%.

## v3.0.95 · 03/12/2026

- 🟩 Port novo: jaxe NVIDIA (em teste). O jaxe agora sai também para placas NVIDIA RTX, com DLSS, geração de quadros e NVIDIA Reflex (a parte NVIDIA é do toto). Fica numa pasta só dele, com os saves separados dos do VIctory AMD. No primeiro JOGAR o launcher baixa os arquivos do DLSS da NVIDIA (uns 70 MB) e, no Windows 10, o Direct3D 12 novo da Microsoft. Antes de abrir, ele monta só os pipelines que as partidas anteriores usaram (segundos depois da primeira vez); a preparação completa do jaxe, que pode passar de uma hora, fica como opção em CONFIGURAR.

## v3.0.94 · 03/12/2026

- 🎬 VÍDEOS DA COMUNIDADE: com o launcher maximizado ou em tela cheia, o vídeo agora preenche o espaço todo do player (antes sobrava uma faixa à direita e embaixo, com a capa aparecendo atrás).

## v3.0.93 · 03/12/2026

- 🔤 Donnie: os acentos do CONFIGURAR voltaram ao normal ("Geração", não "GeraÃ§Ã£o"). O launcher lia as opções do Donnie na codificação errada.

## v3.0.92 · 03/12/2026

- 🧾 REPORTAR: o report agora leva também o log da última partida que o port grava na pasta dele. No VIctory AMD, no Donnie e no Donnie AMD o report chegava só com o começo da abertura, sem o motivo de o jogo ter fechado.
- 🎞️ Leila: geração de quadros do DLSS em 5x e 6x (RTX 50). O motor do Leila usa no máximo o que a placa gera.

## v3.0.91 · 03/12/2026

- 💜 MURAL: mostra quanto já foi arrecadado e quantas doações chegaram, com a barra até a meta. A lista de recados ganhou uma sombra embaixo (como na página dos vídeos), que mostra que tem mais recado e some quando chega ao fim.

- 🔧 VIctory AMD: desde a versão de 03/12 o autor publica dois pacotes, um AMD e um NVIDIA. O launcher agora pega sempre o pacote AMD (antes pegava o primeiro da lista, que podia ser o NVIDIA).

## v3.0.90 · 03/12/2026

- 📊 Dados melhores para otimizar os ports: junto de cada partida (para quem deixa o envio ligado) o launcher passa a mandar quanto o jogo usou de RAM e de memória de vídeo e quanto sobrou livre no Windows, em todos os ports. Medido de fora do jogo, a cada 10 segundos: não custa FPS.

- ⚡ PRÉ-COMPILAR sem pedir toda hora: o "preparar antes de jogar" agora roda uma vez só por versão do port e driver de vídeo. Antes, se ele dava erro ou era parado, voltava a cada JOGAR; e em notebooks com duas placas de vídeo o launcher achava que o driver tinha mudado quando a placa dedicada estava desligada, e pedia para refazer.
- ⚡ sixmoon, Donnie e Whiplash NVIDIA: com a pré-compilação completa já feita pelo launcher, o jogo não pergunta de novo dentro da partida se é para pré-compilar (só com versão nova do port ou driver novo).
- 🖼️ Donnie na janela pequena: os botões (JOGAR, MOD MENU, PLACA DE VÍDEO, CONFIGURAR) passam para a linha de baixo quando não cabem; antes o CONFIGURAR ficava cortado.

- 🧰 LDR Menu e Z-ROX mais firmes: os arquivos do menu (lugares salvos, idioma, registro) agora ficam ao lado do .exe do port, gravados direto pelo Windows. No Whiplash NVIDIA, que não deixa o jogo gravar na pasta dele, o menu não guardava nada e não dava para saber se tinha ligado; nos ports em subpasta, o idioma escolhido no launcher não chegava ao menu. Os lugares que você já salvou são levados para o lugar novo.
- 🧰 LDR Menu e Z-ROX: em alguns PCs o menu não ligava por "sem memória livre perto do jogo" ou "não deu para reservar a memória". Agora ele procura num espaço maior e tenta o trecho seguinte antes de desistir. Vale a partir da próxima versão do mod menu.

## v3.0.89 · 03/12/2026
- 🖼️ Donnie AMD com a arte do Donnie também na biblioteca: a capa e o banner do cartão "Continuar" (antes só o Donnie NVIDIA tinha).

## v3.0.88 · 03/12/2026
- 🛠️ LDR Menu, pelos erros que o painel registrou: as opções de VEÍCULO funcionam no veículo do seu lado (antes só dentro dele: o erro mais comum do menu), o teleporte para o marcador leva o veículo junto (antes pedia para sair dele), criar um veículo estando dentro de outro passa você para o novo, "Eu mesmo" sem ter trocado de personagem avisa em vez de dar erro, e uma arma que o jogo não deixa carregar dá um aviso. Vale a partir da próxima versão do mod menu.
- 🎛️ Donnie: a escolha NVIDIA / AMD agora fica numa caixa PLACA DE VÍDEO ao lado do MOD MENU, bem à vista, e avisa se a escolhida não é a do seu PC. A estabilidade ("Estável · 97% sem cair") passa para a linha das etiquetas do Donnie, onde cabe inteira; no Donnie AMD, enquanto não tem partidas, aparece "NOVO · juntando dados".

## v3.0.87 · 02/12/2026
- 💜 De vez em quando (no máximo uma vez a cada 3 dias, nunca nas primeiras aberturas), um cartãozinho no canto lembra da caixinha com a conta real: quantos PCs jogaram pelo launcher nos últimos 30 dias e quanto isso daria de um PC de testes se cada um mandasse R$ 1. "Agora não" fecha, e o launcher continua grátis.
- 🩹 Jogo que parava na abertura a toda partida depois de mudar a imagem (perfil Series S com DLAA, queda em +0x2219650): o launcher reconhece e um botão CORRIGIR A IMAGEM volta a imagem do Series S para 720p (ou as configurações do port ao padrão).
- ⚙️ CONFIGURAR do Donnie completo: agora mostra todas as opções do F1 do jogo, nas mesmas abas (IMAGEM, LUZ, VELOCIDADE, CONTROLES, SISTEMA), com os mesmos nomes e explicações. A lista vem do próprio Donnie, então launcher e jogo sempre batem. Uma opção sem escolha mostra "Padrão do Donnie" (antes mostrava a primeira da lista como se fosse a escolhida), e mudar uma opção com o Modo do F1 ativo volta o modo para Personalizado, como no jogo.
- 🔴 Donnie AMD: o Donnie agora tem um pacote para placas AMD (RX 6000 ou mais nova). Continua um port só na lista: na página do Donnie, o cartão "NA SUA PLACA" tem a troca NVIDIA / AMD, que já vem marcada pela placa do PC. A base do AMD é o jaxe AMD, o port que mais funciona nas AMD pelos dados do launcher, com a marca do Donnie.

## v3.0.86 · 02/12/2026
- ⌨️ LDR Menu e Z-ROX no Donnie: o F4 (e as outras teclas do menu) agora funcionam. No modo de controle, que é o padrão, o Donnie não passa as teclas para o jogo, e o menu só lia as teclas pelo jogo; agora ele também lê direto do Windows quando a janela do jogo está em foco. Vale a partir da próxima versão do mod menu.

## v3.0.85 · 02/12/2026
- 🪟 Whiplash AMD no Windows 10: a versão nova compilada pelo launcher traz o Direct3D 12 da Microsoft que o Windows 10 precisa (antes fechava logo no começo). Quem ainda tem a versão antiga vê um aviso para atualizar.
- 🔀 O botão TROCAR dos avisos agora escolhe pela placa do PC: numa AMD vai para o VIctory AMD, numa NVIDIA para o Victory NVIDIA (no Whiplash AMD ele mandava para o port de NVIDIA).
- 🏷️ Whiplash: a janela do jogo mostra "Whiplash AMD" ou "Whiplash NVIDIA" (antes mostrava "VIctory" e parecia que o launcher tinha aberto o port errado). Vale a partir da próxima versão do Whiplash compilada pelo launcher.
- 🎨 Todos os botões principais se ajustam ao texto, inclusive o da biblioteca ("ESCOLHER PASTA" não passa mais da borda).
- 🚗 LDR Menu: criar um veículo com a tecla segurada ou cliques seguidos não cria mais vários carros um dentro do outro (um por vez).

## v3.0.84 · 02/12/2026
- 📍 O Donnie, o port do próprio launcher, fica fixo no topo da lista de ports.
- 🩺 Quedas logo ao abrir que só apareciam no terminal do jogo agora entram como queda (antes contavam como partida normal), e o Whiplash AMD numa placa NVIDIA vira aviso vermelho antes de jogar.

## v3.0.83 · 02/12/2026
- 🖼️ Biblioteca: com o Donnie, o "Continuar jogando" mostra o banner dele.
- 📌 VERSÕES: dá para voltar e ficar na versão instalada (FICAR NESTA), e no Darner as versões sem arquivo para baixar não aparecem mais.
- 🔧 Darner: quando o autor publica uma versão sem o darner.exe, o launcher usa a anterior que tem o arquivo (antes dava "404 (Not Found)" ao baixar) e pega a nova assim que o arquivo aparecer.

## v3.0.82 · 02/12/2026
- 🔧 Darner: a versão é encontrada mesmo com o GitHub no limite de consultas, e o launcher guarda um backup de cada versão (vindo da origem oficial). Antes aparecia "Não foi possível conectar ao GitHub".
- 🎨 O botão principal se ajusta ao texto: "TENTAR NOVAMENTE" e os outros textos longos não passam mais da borda.
- 💡 Port de NVIDIA numa placa AMD: o aviso agora recomenda (e troca para) o VIctory AMD, o port AMD que menos cai.

## v3.0.81 · 02/12/2026
- ⏹️ Com o jogo aberto, o botão vira FECHAR O JOGO (clique duas vezes para confirmar): para quando o Alt+F4 não fecha o jogo.
- 📌 VERSÕES: escolher a versão mais nova de um port agora instala ela mesma (no foxhound, a v0.8.3 voltava para a v0.8.2).
- 🏍️ LDR Menu: criar uma moto ou bicicleta não deixa mais o personagem travado ao lado dela; ele monta pela animação do jogo.
- 🆕 Port novo: Darner, o VIctory NVIDIA com o nome novo e o trabalho mais recente, para placas NVIDIA RTX. Fica numa pasta só dele (não mexe nos saves nem no cache do Victory NVIDIA): escolha DARNER na lista de ports.
- 🆕 Port novo: Donnie (beta), o port do próprio Launcher do Rafa. Nasceu do sixmoon, é para placas NVIDIA RTX e tem o menu F1 dele: escolha DONNIE na lista de ports.
- 🎮 LDR Menu: quando o personagem aparece, o jogo mostra "LDR Menu pronto: aperte F4 para abrir" e, se ninguém abriu em 4 minutos, lembra uma vez.

## v3.0.80 · 02/12/2026
- 🦊 foxhound: o Streamline baixado pelo launcher agora fica marcado no foxhound. Antes os arquivos eram baixados, mas o foxhound não sabia onde estavam ("not set: no DLSS"), e o DLSS e a geração de quadros não faziam efeito. Lembrete: a geração de quadros só funciona com o DLSS ligado.

## v3.0.79 · 02/12/2026
- 🎮 LDR Menu e Z-ROX: se o jogo não desenhar o menu depois do F4, ele fecha sozinho em 5 segundos (antes ficava aberto invisível segurando o teclado) e o próximo F4 tenta de novo.

## v3.0.78 · 02/12/2026
- 🛠️ Com "Preparar sozinho antes de jogar" ligado, quem ainda não tinha jogado pelo port via o PRÉ-COMPILAR rodar de novo a cada JOGAR. Agora, com os shaders prontos, ele espera você jogar (os pipelines vêm depois da primeira partida).

## v3.0.77 · 02/12/2026
- ⚡ Leila: na primeira vez de cada versão nova, o jogo faz o "aquecimento" do launcher do Leila (fecha uma vez e abre de novo sozinho). Sem isso, a primeira partida de uma versão nova podia ficar em uns 14 FPS com o DLSS e a geração de quadros.
- 🛠️ Quando o jogo se reinicia sozinho (o aquecimento da primeira abertura de uma versão nova, ou uma opção do F1 que pede reiniciar), o launcher espera ele voltar: antes ele achava que o jogo tinha fechado, parava de acompanhar a partida e não avisava se ela caísse depois.
- 🩺 Quando o jogo não abre, o launcher agora mostra o motivo de verdade (antes, no RAZDA4A XEN, o aviso era só "Pressione qualquer tecla"): DLL do FSR apagada pelo antivírus, arquivo do jogo corrompido ou faltando, ou placa sem Direct3D 12, cada um com o que fazer.
- 🩺 cool_fox: quando ele cai logo na abertura por não rodar na sua placa (a queda mais comum dele), o launcher avisa e oferece trocar para o port que menos cai na sua placa.
- 🛠️ O launcher não fecha mais sozinho quando uma parte dele some com ele aberto (o torrent dos presentes, os avisos da janela), e avisa quando é aberto de dentro do .zip (extraia antes).
- 🛠️ LDR Menu e Z-ROX: o que eles guardam (os lugares salvos e o idioma do LDR Menu, as roupas do Z-ROX) não ficava salvo na primeira vez num port ("can't create the mod's folder"). Agora a pasta é criada antes do jogo abrir.

## v3.0.76 · 02/12/2026
- 🛠️ VIctory xmem: o PRÉ-COMPILAR parava na hora com "StandardOut has not been redirected" (era o launcher, que não pedia a saída do run.sh dele). Agora ele traduz e monta os pipelines até o fim.
- 🆕 Port novo: **Leila** (de tshado). É o Victory NVIDIA com os patches do Leila: mais leve no processador, sem cenas pretas nem manchas escuras na água, saves também em JSON, mouse e teclado, DLSS e geração de quadros, e um mod menu próprio no F4 (o MOD MENU do launcher também funciona nele). O launcher compila o motor dele a partir do código e usa as mesmas opções e padrões do launcher do Leila, no CONFIGURAR.
- 🆕 NOVO: **LDR Menu**, o nosso mod menu completo (modo história). No botão MOD MENU, clique no nome embaixo e escolha LDR MENU. Ele fala a língua que você escolheu no launcher (português, inglês, espanhol ou russo) e tem: Modo Deus num clique, teleporte para o waypoint, "voltar para onde estava" e lugares salvos com nome, os últimos veículos criados no topo, todas as armas e munição cheia, nível de procurado de 0 a 6 estrelas, personagens, roupas, clima, câmera lenta, noclip, pular missão e cena. Se uma opção não der certo, ele avisa na tela o porquê. Feito no SDK do Z-ROX e ligado pelo Carregador do Rafa, sem programa externo.
- 🎮 O LDR Menu é o mod menu padrão (quem já tinha escolhido outro continua com ele), e a escolha do mod menu ficou bem mais fácil de ver: um botão embaixo de MOD MENU que abre cartões com cada opção.
- 🛠️ mandy no perfil Series S (o "Desempenho"): o jogo caía nas cenas pesadas (erro 0xc0000094), porque a resolução automática dele descia abaixo de 720p e o FSR 4 do próprio jogo não aceita isso. Agora o launcher segura o Series S nos 720p de sempre.
- 🛠️ mandy "não abria" num PC que nunca tinha aberto ele antes (a pasta de dados ainda não existia e o script parava antes de começar). Agora o launcher cria a pasta antes.

## v3.0.75 · 02/12/2026
- 🎮 MOD MENU no Whiplash AMD e no Whiplash NVIDIA (o Menu do Rafa e o Z-ROX): os dois carregam o mod menu como os outros ports da família.
- 🛠️ ReVIctory: o PRÉ-COMPILAR parava com "os error 3" num PC que nunca tinha jogado, depois de traduzir todos os shaders (a pasta dos pipelines ainda não existia). Agora o launcher cria a pasta antes, e ele vai até o fim.
- 🛠️ Painel: aba WHIPLASH. Cola o magnet da build nova e clica em COMPILAR E PUBLICAR: o GitHub baixa, confere, compila os dois Whiplash e publica, com o código-fonte e o .torrent guardados como backup.

## v3.0.74 · 02/12/2026
- 🆕 Ports novos (em teste): **Whiplash AMD** e **Whiplash NVIDIA**, do time Whiplash. Eles só publicam o código-fonte, num torrent: o launcher baixa esse código pelo GitHub, confere peça por peça, compila e instala como os outros. O AMD tem o ray tracing do Series X e o FSR 4K; o NVIDIA, DLSS, geração de quadros até 6x (RTX 50) e o menu F1 (o CONFIGURAR mexe no mesmo arquivo dele). Saves e cache ficam numa pasta só de cada um, sem misturar com os do Victory.
- 🛡️ Do launcher do Whiplash: o SEU PC ESTÁ PRONTO? agora confere os arquivos do jogo pelo SHA-256 (avisa se o jogo não é a versão 1.0.2.1, se está corrompido ou se falta DLL), e nos ports do Whiplash o launcher fecha o jogo antes de o Windows travar quando a memória do PC acaba.
- 🔒 Os logs que vão nos relatórios escondem o nome do usuário também nos caminhos escritos com / e em JSON.
- 🎮 NOVO (em teste): o mod menu Z-ROX, como opção ao Menu do Rafa. No botão MOD MENU, clique no nome embaixo e escolha: o Z-ROX troca de personagem (Jason, Lucia, Mandy), mexe nas roupas, chama companheiro, coloca objetos, tira os NPCs, tem noclip e pula missão. É compilado pelo próprio launcher a partir do código dele e entra pelo Carregador do Rafa, sem o Z-ROX.exe que o Windows acusa como vírus.

## v3.0.73 · 02/12/2026
- 📝 NOVO: REPORTAR UM PROBLEMA (menu Reports). Conte o que aconteceu, anexe até 4 prints (arraste, cole com Ctrl+V ou escolha) e mande: o launcher já leva junto o seu PC, a versão do port, as configurações e o log, sem o seu nome. A resposta da equipe aparece em MEUS REPORTS, e o launcher avisa quando chega.

## v3.0.72 · 02/12/2026
- 📚 Biblioteca nova: os ports numa fileira que rola para o lado (com a roda do mouse, deslizando), com cartões maiores e a capa inteira, sem cortar. O último port que você usou vem primeiro.
- ✅ ReVIctory saiu do EM TESTE.
- 🎬 Vídeos da comunidade: agora dá para assistir no próprio launcher. Clicou no vídeo, ele cresce da miniatura até ocupar a tela do port e já começa a tocar (com pular, volume e tela cheia). Esc ou o X fecha. Num PC sem o WebView2 do Windows, abre no navegador como antes.
- 🔁 Não tem mais espera de 2 dias para trocar o seu vídeo: troque quando quiser (o novo passa pela aprovação, e o antigo fica no ar até lá).

## v3.0.71 · 01/12/2026
- 🎮 MOD MENU: quando o menu do F4 não consegue aparecer na tela (os atalhos F5 a F9 funcionam, mas o menu não), o launcher agora percebe no fim da partida e diz o que fazer: desligar a geração de quadros e os overlays (MSI Afterburner / RivaTuner, Discord, Steam, GeForce). E o motivo vai para o painel, para a correção de vez.
- 🔗 Vídeos da comunidade: cada vídeo ganhou o botão COPIAR LINK, e quem tem vídeo aprovado no port ganha o COPIAR O LINK DO MEU VÍDEO. Colado no Discord, o link vira um cartão com a capa, o PC de quem gravou e o vídeo tocando ali mesmo.
- 🛠️ foxhound: a geração de quadros "Ligada" não fazia nada com o DLSS desligado, ou em placas abaixo da RTX 40. Agora o CONFIGURAR liga o DLSS junto (e avisa), e o SEU PC ESTÁ PRONTO? avisa quando a sua placa não faz a do DLSS, sugerindo a do AMD FSR 3, que roda em qualquer placa.
- 🩺 "Imagem Incorreta ... 0xc0e90002" ao abrir o jogo: é o Controle Inteligente de Aplicativos do Windows bloqueando os arquivos que o port prepara. Agora o SEU PC ESTÁ PRONTO? avisa antes de jogar quando ele está ligado, e o aviso de queda explica o erro, com o botão que abre a Segurança do Windows no lugar certo.
- 🛠️ foxhound: o mod menu não ligava quando o jogo era aberto pela janela do foxhound que fica aberta depois de uma partida. Agora o JOGAR do launcher fecha essa janela antes e abre tudo de novo, já com o mod menu. E quando o jogo fecha, o launcher volta na hora, em vez de ficar em "JOGO ABERTO".
- 🎬 Port ainda sem vídeo da comunidade: no lugar da galeria vazia, um convite para ser o primeiro a mostrar o port rodando, com o botão ENVIAR O PRIMEIRO VÍDEO.
- ✨ Na tela do port, uma sombra suave embaixo dos cartões mostra que dá para rolar até os vídeos da comunidade (e o atalho ⌄ VÍDEOS DA COMUNIDADE leva direto). Some quando você rola.

## v3.0.70 · 01/12/2026
- 🐧 Launcher no **Linux** (em teste), para placa AMD: o port de lá é o **VIctory xmem**. O launcher baixa e prepara tudo pelo setup.sh dele (na primeira vez demora; se faltar alguma ferramenta, ele diz quais instalar), com JOGAR, PRÉ-COMPILAR e CONFIGURAR. Baixe o LauncherDoRafa-linux-x64 na página de releases.
- 🆕 Port novo (em teste): **ReVIctory**, para placas AMD RX 9000, mirando 30 fps firmes, com FSR 4, geração de quadros e ray tracing. O ReVIctory não publica o programa pronto: o launcher compila a partir do código dele e instala com um clique. CONFIGURAR com preset rápido, PRÉ-COMPILAR com barra e as teclas do mouse e teclado. Pede 32 GB de RAM ou mais.

## v3.0.69 · 01/12/2026
- 🛠️ VIctory AMD voltou a funcionar: o port mudou de nome para **jaxe** (jaxe.exe e jaxe.ps1) e o launcher dava "não tem o victory.exe" e não deixava jogar nem pré-compilar. Agora instala o jaxe na mesma pasta do VIctory AMD, leva junto as suas opções, e as versões antigas (em VERSÕES) continuam abrindo.
- 🏷️ Ports que perderam o repositório oficial (hoje: Victory NVIDIA, ScarlettPort e RAZDA4A XEN) aparecem marcados com **SÓ BACKUP** e vão para o fim da lista, com o filtro "Só backup" na Biblioteca. Eles continuam instalando e atualizando pelas versões que o launcher guardou. O VIctory AMD mostra o nome novo (AGORA: JAXE).
- 🛠️ Ports só pelo backup instalam sempre a versão mais nova de verdade (antes podia vir uma versão mais velha, ou a versão de teste do Victory NVIDIA), e a tela VERSÕES mostra todas as versões guardadas, da mais nova para a mais velha.
- 🛠️ Desinstalar o RAZDA4A XEN ou o VIctory AMD não apaga mais os saves, o cache e as opções (ficavam dentro da pasta do port e iam junto).

## v3.0.68 · 01/12/2026
- 🛠️ Corrigido: o VIctory AMD às vezes era instalado com o arquivo errado (o código-fonte, que vem junto na release), e o launcher dizia "precisa estar instalado na pasta do jogo". Agora ele sempre pega o pacote certo, e quem ficou assim é consertado sozinho ao abrir o launcher.

## v3.0.67 · 01/12/2026
- ✨ Alerta de procurado mais bonito: os botões de baixo ficam juntos e do mesmo tamanho, e para quem já deu estrela o convite aparece à vista, com o botão COPIAR O CONVITE.
- 🛠️ Terminal sem códigos estranhos: as cores que os ports mandam para a janela preta ("[32m INFO[0m") não aparecem mais cruas no meio do texto.
- 🛠️ PRÉ-COMPILAR numa versão nova (VIctory AMD e outros): quando os shaders ficam prontos mas ainda não tem pipeline para montar, o launcher agora mostra "✓ shaders prontos, pode jogar" (os pipelines vêm depois da primeira partida), em vez de parecer que deu errado.

## v3.0.66 · 01/12/2026
- 🎬 Novo: VÍDEOS DA COMUNIDADE na página de cada port, logo abaixo dos cartões, como nas lojas de jogos: a miniatura de cada vídeo com o play, quem gravou e o PC (placa, RAM e FPS; o resto ao passar o mouse). Clique para assistir. Mande o seu: MP4 de até 300 MB, com um Pix de R$ 1 contra spam. Cada vídeo é conferido antes de aparecer, cada port mostra até 3, e você pode trocar o seu a cada 2 dias. Port cheio? O launcher leva você para o canal de specs e prints do Discord.

## v3.0.65 · 01/12/2026
- 📥 Novo: IMPORTAR SAVE na tela de Saves. Traga o seu save de outro PC, de outro launcher ou de um .zip que mandaram: escolha o arquivo ou a pasta (pode ser a pasta "data" inteira) e o launcher acha o save lá dentro e põe no port que você joga. O save que estava antes fica guardado nos backups.
- 🩺 SEU PC ESTÁ PRONTO? agora confere os arquivos do jogo: aponta os arquivos .rpf cortados, zerados ou duplicados ("appdata0 (1).rpf"), que fazem o jogo fechar logo ao abrir com "code -2147483645". E esse erro, quando acontece, vem explicado no aviso de queda.
- 🛠️ Mod menu: as opções que davam erro no jogo saíram do menu (encher o pente da melhor arma, matar ou apagar as pessoas por perto) ou foram para "Opções em teste" (parar o relógio, pular). Para munição, use "Arma atual sempre cheia".
- 🛠️ Mod menu: liga também quando o port carrega o jogo antes do carregador do menu, e o relatório do painel passou a mostrar certo se o menu ligou (antes, um processo auxiliar do port, como a pré-compilação, fazia parecer que não).

## v3.0.64 · 01/12/2026
- 💬 MURAL com aviso de recado novo: o item do menu mostra quantos recados você ainda não viu (com o menu recolhido, uma bolinha no ícone), e os novos chegam marcados com NOVO.
- 🛠️ Pasta dos saves errada: se em SAVES estiver escolhida a pasta do jogo (ou a de um port), o launcher volta sozinho para a automática, e não deixa escolher essa pasta de novo. Era isso que fazia o backup tentar copiar o jogo inteiro.
- 🛠️ Backup do save não cria mais arquivo gigante: se a pasta dos saves tiver mais de 1 GB (não é só save, é a pasta do port com o cache), o backup não é feito e a atualização segue. E o .part de um backup interrompido é apagado sozinho.
- ⚡ Terminal mais leve: com o jogo aberto (o launcher escondido perto do relógio), ele não lê nem desenha mais nada, e na tela mostra só o fim do que o port escreveu (o log inteiro continua no ABRIR O LOG).

## v3.0.63 · 01/12/2026
- 🛠️ mandy: o jogo não se fecha mais sozinho quando a carga demora (o "vigia" do jogo encerrava o processo depois de 30 s sem avançar, comum enquanto o driver compila). Vale até nas versões mais antigas do mandy.
- 🛠️ mandy: as versões novas só chegam depois de passar nos testes do próprio mandy, no máximo uma a cada 6 horas (antes ia todo commit novo, inclusive os quebrados).
- 🛠️ cool_fox: o perfil da RTX 5070 Ti virou "16 GB ou mais", como no cool_fox novo (antes dava "Não achei o script"). A pré-compilação agora usa as mesmas opções da partida, então o que ela prepara serve de verdade.
- 🛠️ cool_fox no Windows 10: o launcher avisa antes de jogar que o autor diz que ele só roda no Windows 11, com o botão para trocar de port.
- 📊 Relatórios mais certos: o launcher agora olha como o jogo fechou. Erro que o próprio port trata não conta mais como queda, e queda que só aparecia no terminal passa a ser contada.
- 🛡️ PRÉ-COMPILAR mais leve: o número de processos que compilam os shaders ao mesmo tempo agora segue a RAM do seu PC (antes podiam ser 8 de uma vez e, em PCs de 16 GB, a memória ia a 100%). E nada da pré-compilação continua rodando escondido: se o launcher fechar, tudo para junto.
- 🛠️ Corrigido: "Guardando o seu save antes de trocar..." ficava rodando sem fim para quem não tinha save. Agora só faz o backup quando tem save de verdade, e a pasta de dados grandes do jogo (storage) não entra mais no zip.
- 🛠️ Corrigido: trocar de port no meio de uma atualização deixava o aviso "Espere terminar..." no lugar do andamento para sempre. Agora o aviso some em 3 segundos e o andamento volta.
- 💬 Novo: MURAL no menu da esquerda, com os recados de quem ajudou o projeto. Dá para reagir a cada recado com um clique (❤️ 🔥 😂 👏 🙏) e, discretamente lá embaixo, deixar o seu (pela caixinha).
- ⭐ Quem já deu estrela agora vê o alerta de procurado a cada 5 aberturas, com um botão que copia um convite para mandar a um amigo.
- 🛠️ Corrigido: a caixinha (o coração) abria por trás das telas de Relatórios, Pastas e Saves.

## v3.0.62 · 01/12/2026
- 🛠️ Corrigido: no sixmoon 1.x, com o "Mouse e teclado" ligado (a configuração recomendada dele liga), o controle só funcionava no F1 e o jogo não aceitava o A na tela de início, nem aberto pelo sixmoon.exe. Agora, com um controle de Xbox conectado, o launcher desliga o mouse e teclado do sixmoon sozinho (como já fazia no Victory) e liga de volta quando você jogar sem controle. A opção também aparece em CONFIGURAR.

## v3.0.61 · 01/12/2026
- 🛠️ Corrigido: aberto sem janela preta, o jogo às vezes ficava sem o foco do Windows e o controle e o teclado não respondiam ("não dá para apertar A para começar"). Agora o launcher abre o jogo direto (o Windows deixa ele na frente) e, nos ports que abrem por script, confere que o jogo ficou com o foco quando a janela aparece.

## v3.0.59 · 01/12/2026
- 📊 Corrigido: o launcher contava como queda um aviso que não é queda ("first-chance exception", que o foxhound e o mod menu escrevem no log). Por isso o foxhound aparecia "com problemas" sem cair. As contas do servidor também foram corrigidas.
- ⏳ "Preparar sozinho antes de jogar" agora vem ligado: na primeira vez e quando o port ou o driver mudar, o JOGAR pré-compila antes (com a barra) e abre o jogo quando termina. Dá para desligar no PRÉ-COMPILAR.
- 🚫 Placa que não roda o jogo (sem mesh shaders, como GTX 10 e RX 580) agora aparece já na Biblioteca: "SUA PLACA NÃO RODA" nos cartões.
- ❓ Quando o jogo fecha em menos de 3 minutos, o launcher pergunta o que houve (tela preta, travou ou só testando). Se foi tela preta, já oferece o PRÉ-COMPILAR.
- 🎮 Mod menu: corrigido o CRIAR VEÍCULO que trazia outro veículo (pedia a moto e vinha o barco, ou o modelo anterior).
- 🛠️ Quando o jogo não abre, o relatório agora leva o que o port escreveu (antes dizia só "não apareceu em 60 segundos"). E o antivírus bloqueando o sixmoon passa a ser reconhecido, com o botão que resolve.

## v3.0.58 · 01/12/2026
- ✅ ScarlettPort saiu do "em teste": tem ido bem para quem joga.
- ✨ Ao clicar JOGAR, o terminal aparece e ganha a tela toda, com uma transição suave (os cartões de baixo saem). RECOLHER traz os cartões de volta.
- 🎮 MOD MENU também no mandy e no ScarlettPort (em teste, como nos outros).

## v3.0.57 · 01/12/2026
- 🛠️ Corrigido: o PRÉ-COMPILAR do ScarlettPort parava na etapa 2 com "For more information, try '--help'". Agora ele usa o preload da própria engine (as três etapas), e erros assim aparecem com o motivo de verdade.
- 🖥️ Nenhum port abre mais janela preta: ao clicar JOGAR ou PRÉ-COMPILAR, o banner escurece e mostra um TERMINAL com o que o port está escrevendo, ao vivo. Dá para EXPANDIR (o terminal desce até o fim da tela), COPIAR, ABRIR O LOG ou ESCONDER; depois, VER O TERMINAL mostra de novo. Os logs ficam salvos.
- ⏳ PRÉ-COMPILAR começa direto no botão: as etapas aparecem uma a uma na barra de baixo do JOGAR, e VER DETALHES abre a tela com as três barras.

## v3.0.56 · 01/12/2026
- ✨ Menu da esquerda: o topo (Biblioteca, Saves, Pastas, Relatórios) fica fixo e só a lista de ports rola, com uma barra de rolagem fina na cor do launcher.
- 🛠️ Corrigido: o download do mandy às vezes falhava com "618 (jwt:expired)"; agora o launcher tenta de novo sozinho.
- 💾 Save pronto: a mensagem agora diz em qual port ele entrou (cada port tem os saves dele) e o launcher confere se os arquivos ficaram no lugar. Com outros ports instalados, aparece COLOCAR TAMBÉM NO (outros ports).
- 🖥️ "Seu PC está pronto?" compara o seu PC com o de quem joga bem o port (RAM e memória da placa, pelos dados do launcher) e, se estiver abaixo, oferece o preset mais leve.
- 📋 Depois de uma queda, o botão COPIAR DIAGNÓSTICO copia a placa, a versão, as configurações e o erro, para colar no Discord ou numa issue do autor do port.
- 🎛️ Preset para todos os ports: marque "Usar este preset em todos os ports" no CONFIGURAR e cada port recebe esse preset quando você abrir ele.
- ⏳ Opção "Preparar sozinho antes de jogar" (no PRÉ-COMPILAR): quando o port ou o driver de vídeo mudar, o JOGAR pré-compila antes, com a barra, e abre o jogo quando terminar.
- 🪟 JOGAR do mandy sem a janela de PowerShell.
- 🧪 CONFIGURAR → AVANÇADO: variáveis extras de cada port (para quem sabe o que está fazendo).
- ⏳ PRÉ-COMPILAR do foxhound: o launcher agora mostra a etapa, a barra e quanto falta (lidos da janela dele), e avisa quando terminou. Antes ficava "preparando os shaders" para sempre, mesmo depois de pronto. No JOGAR do foxhound, a preparação antes de abrir o jogo também aparece com a barra.
- ⏳ PRÉ-COMPILAR do VIctory AMD, do mandy e do ScarlettPort agora roda dentro do launcher, sem abrir janela de terminal: a tela mostra as etapas, a barra e a porcentagem, dá para esconder e parar, e o log fica salvo (Pastas → logs do launcher). No JOGAR do mandy, a preparação antes de abrir o jogo também aparece com a barra.

## v3.0.55 · 01/12/2026
- 💾 Antes de trocar a versão de um port, o launcher faz um backup do seu save e confere se ele ficou certo, arquivo por arquivo. Se não der (disco cheio, por exemplo), não troca nada e mostra o botão ATUALIZAR SEM BACKUP.
- ↩️ Voltar para a versão anterior com um clique: no ⋯ do port na Biblioteca. E se o jogo cair ou não abrir logo depois de trocar de versão, o aviso já mostra VOLTAR PARA A (versão de antes).
- 📊 SUA ÚLTIMA PARTIDA, no card NA SUA PLACA: quanto tempo jogou, o FPS médio e o mínimo, como terminou e se a versão nova está melhor ou pior que a de antes no seu PC. Fica só no seu PC.
- 📈 NA SUA PLACA agora mostra também o FPS mínimo típico de quem tem a sua placa e de quanto em quanto tempo o jogo cai (por hora jogada).
- 🧯 O jogo caiu por falta de memória ou com a placa parando de responder? O aviso oferece o preset Desempenho (ou o Modo seguro do XEN) com um clique.

## v3.0.54 · 30/11/2026
- 💾 Save pronto novo em SAVES PRONTOS: "70% da história + dinheiro" (999.999.999), feito pela comunidade. Usar um save pronto agora sempre mantém as configurações do seu jogo.
- 🆕 Port novo (em teste): **ScarlettPort**, com a engine baseada no Victory NVIDIA, para NVIDIA e AMD, com DLSS, geração de quadros e importação de save do PS5. Opções no CONFIGURAR (com preset rápido), teclas editáveis em TECLAS e PRÉ-COMPILAR.
- 🛠️ Corrigido: clicar no ⋯ de um port na Biblioteca abria o port; agora abre só o menu.
- 🛠️ Corrigido: a caixinha de Natal mostrava "Não deu para gerar o Pix".
- ✨ O menu da esquerda agora recolhe e abre com uma transição suave.

## v3.0.53 · 30/11/2026
- 🎛️ Preset rápido (Qualidade, Equilíbrio, Desempenho) também no mandy, no VIctory AMD e no foxhound.
- ⌨️ Botão TECLAS em todos os ports, na linha CONTROLE: no Victory troca as teclas; nos outros mostra as teclas de cada um (e no foxhound leva para a janela onde se trocam).
- ⋯ Na Biblioteca, cada port tem um menu: parar ou voltar a atualizar sozinho, escolher a versão, abrir a pasta e desinstalar (os saves e as configurações ficam).
- 📥 A Biblioteca agora mostra o que está acontecendo (baixando, atualizando, preparando), com a barrinha de progresso.
- 🛠️ O coraçãozinho da caixinha de Natal agora aparece desde novembro (antes só a partir de 1º de dezembro).

## v3.0.52 · 30/11/2026
- ⚙️ VIctory AMD e foxhound: o CONFIGURAR agora mostra as opções aqui no launcher (antes abria a janela de cada um, a do VIctory AMD com um terminal). O botão JANELA DO PORT continua lá para as opções avançadas.
- 🗂️ Saves, Pastas, Presente de Natal e Relatórios agora abrem como páginas, no lugar da Biblioteca, em vez de janelas por cima.
- 🧹 Menos botões repetidos: as configurações ficam só dentro do port (CONFIGURAR), e os atalhos de saves e pastas lá em cima saíram (estão no menu da esquerda).
- 🛠️ Corrigido: o coraçãozinho da caixinha de Natal não aparecia. E a seta do menu recolhido ficou alinhada com os ícones.

## v3.0.51 · 30/11/2026
- 💬 Mural de quem ajudou: quem faz um Pix pela caixinha pode deixar um apelido e um recado curto, que todo mundo vê na caixinha (o valor não aparece).
- ❤️ Caixinha de Natal (opcional): o coraçãozinho lá em cima abre um Pix com o valor que você escolher. As doações ajudam a montar um PC para testar os ports de perto. Ninguém é obrigado.
- 🏆 Os ports agora aparecem do mais estável para o menos (na barra lateral e na Biblioteca), pelos dados de quem joga pelo launcher.
- ⚡ mandy: o PRÉ-COMPILAR agora prepara os shaders sem abrir o jogo, numa janela que avisa quando termina.
- ⭐ O alerta de procurado agora aparece de vez em quando (no máximo a cada 2 dias), só enquanto tiver mais gente online do que estrelas no GitHub.
- 🛠️ mandy: o launcher achava que o jogo tinha fechado enquanto o mandy ainda preparava os shaders. Agora ele espera o jogo de verdade, e se o mandy não conseguir abrir, avisa o motivo.
- 🛠️ Corrigido: depois de trocar o idioma, as bolinhas de saúde dos ports, o "% sem cair" e os números da sua placa sumiam.
- ✅ O VIctory AMD saiu do teste: tem funcionado muito bem.
- 📚 Biblioteca nova: a primeira tela mostra "Continuar jogando" (com o JOGAR do último port) e a grade com a capa de cada port, o estado na sua placa e a bolinha de saúde. Clique num port para abrir a tela dele (no controle, B volta para a biblioteca).
- ↔️ O menu da esquerda agora recolhe: o botão « lá embaixo deixa só os ícones (o launcher lembra a escolha).

## v3.0.50 · 30/11/2026
- ⭐ Campanha das estrelas: depois da abertura, uma tela pedindo uma estrela no GitHub, com quantas pessoas estão online e quantas estrelas o projeto tem. "JÁ DEI ESTRELA" faz ela sumir de vez.
- 🆕 Port novo (em teste): **mandy** (Leonida Continued), para NVIDIA e AMD, com menu F1, trainer no F4 e Frame Generation. O mandy não publica o programa pronto, então o launcher compila a partir do código deles: cada versão nova aparece em VERSÕES. As opções ficam no CONFIGURAR, e a logo deles está na capa.
- 📊 Aba nova "Relatórios" na barra lateral: os problemas mais comuns de cada port nos últimos 7 dias (quantas vezes, em quantos PCs, em quais placas, drivers e versões), de quem joga pelo launcher, tudo junto e anônimo. Dá para ver se o seu problema é só seu.
- ✅ "Seu PC está pronto?": com o Frame Generation ligado, o launcher confere se o "Agendamento de GPU acelerado por hardware" do Windows está ligado (sem ele a geração de quadros não funciona) e leva direto para a tela onde liga.
- 🗂️ O launcher agora confere também os arquivos de dados do jogo (data.rpf, packs.rpf, script.rpf e shaders.rpf). Se faltar algum na pasta do jogo, ele avisa antes de abrir, em vez de o port fechar com um erro em inglês.
- ⚡ foxhound: o DLSS e o Frame Generation precisam do Streamline da NVIDIA. Agora, numa placa NVIDIA, o launcher oferece baixar com um clique (opcional, uns 70 MB, direto da NVIDIA) e já põe na pasta certa.
- 🛡️ Quando o Windows bloqueia o port (Controle Inteligente de Aplicativos), o launcher agora explica o que aconteceu e abre a tela certa da Segurança do Windows, em vez de só mostrar um erro.
- 🎮 O MOD MENU virou uma chavinha ao lado do JOGAR. Ligada, o JOGAR abre com o mod menu; desligada, o jogo normal.
- 🎨 Visual novo, no estilo das lojas de jogos: barra lateral com os ports (capa, nome e a bolinha de saúde de cada um), o PRESENTE DE NATAL em destaque, o banner do port com o JOGAR, o MOD MENU e o CONFIGURAR, e embaixo as novidades, os números da sua placa e o que falta para jogar. A abertura, as 6 estrelas e a faixa da Tropa do Juvitando continuam.
- 💾 Leve seu save de um port para outro: no 💾 Backup dos saves aparece "SEUS SAVES NOS OUTROS PORTS", com a data de cada um e um botão TRAZER PARA CÁ. E se o seu save mais novo estiver em outro port, o launcher avisa perto do JOGAR. O save do port atual é guardado antes, e as configurações do jogo dele ficam.

## v3.0.49 · 30/11/2026
- 🛠️ Corrigido: abrir o launcher duas vezes seguidas (dois cliques rápidos no ícone) podia fazer ele fechar sozinho.
- 🛠️ Corrigido: no RAZDA4A XEN, cool_fox, foxhound e VIctory AMD, quando o jogo demorava mais de 1 minuto para abrir (preparando na primeira vez), o launcher avisava "o jogo não abriu" mesmo com o jogo abrindo logo depois.
- ⚠️ Embaixo de "Sua placa": se o port escolhido cai muito com a sua placa (pelos dados de quem joga pelo launcher), o launcher avisa antes de você jogar.
- 🎮 MOD MENU: "Encher o pente da melhor arma" e "Matar os pedestres por perto" deram erro em alguns PCs e foram para Configurações > Opções em teste.

## v3.0.48 · 30/11/2026
- 🌴 Tela nova: o banner com o mascote do launcher no lugar do pôr do sol desenhado. Depois da abertura, a cena assenta com um zoom leve e os botões entram um depois do outro.
- ✨ Abertura mais caprichada: o brilho agora passa por dentro da logo e do nome, e o som da sirene só começa quando a imagem já está na tela (antes ele tocava antes de a janela aparecer).

## v3.0.47 · 30/11/2026
- 🎮 MOD MENU (EM TESTE) agora em TODOS os ports: além do Victory NVIDIA e do RAZDA4A XEN, também no sixmoon, cool_fox, foxhound e VIctory AMD. Mesmo botão ao lado do JOGAR. Nesses quatro é a primeira vez: se não ligar ou travar, conte no Discord (o launcher já manda o que aconteceu para a gente).

## v3.0.46 · 30/11/2026
- 🔄 O mod menu se atualiza sozinho: quando sai um pacote novo, o launcher baixa em segundo plano assim que abre, e o MOD MENU já entra com ele. Ninguém precisa fazer nada.
- 🎮 MOD MENU na versão mais estável: ao clicar em MOD MENU, se pelos dados de quem joga pelo launcher outra versão do port estiver bem mais estável com o mod menu, o launcher mostra os números e oferece trocar para ela com um clique (ou jogar com a sua, e ele não pergunta mais).
- 📊 A versão "recomendada" agora leva em conta quantas partidas cada versão tem: uma versão nova com poucas partidas não passa mais na frente de uma testada por milhares de pessoas só por sorte.
- 🛠️ Corrigido: o botão MOD MENU podia sumir do launcher quando saíam muitas versões novas dos ports de uma vez. Agora ele acha o mod menu sempre.

## v3.0.45 · 30/11/2026
- 🌅 Corrigido: a faixa da Tropa do Juvitando podia tapar o atalho do save e as NOVIDADES. Agora ela fica na parte de cima do sol e sobe sozinha para dar espaço, em qualquer tamanho de janela.
- 🎮 MOD MENU: quando o jogo carrega, aparece um aviso de como abrir o Menu do Rafa (F4 ou, no controle, RB + seta para a esquerda), e ele lembra mais uma vez se você ainda não abriu.

## v3.0.44 · 30/11/2026
- 🔴 NOVO port (em teste): VICTORY AMD, para placas AMD RX 6000 ou mais novas. É uma versão do RAZDA4A XEN com FSR 4 também nas RX 6000/7000, ajuste automático para a sua placa e mouse e teclado no carro. O launcher baixa, atualiza e guarda as versões como nos outros ports; CONFIGURAR e PRÉ-COMPILAR abrem a janela de opções do próprio VIctory AMD. Os saves e o cache ficam na pasta dele, separados dos outros ports.
- 🧭 Os botões dos ports agora ficam numa grade de 3 por 2, alinhada com o resto da coluna (NVIDIA em cima, AMD embaixo).
- 🌅 A faixa da Tropa do Juvitando agora fica bem no meio do sol, em qualquer tamanho de janela, e clicar nela abre o canal do Juvitando no YouTube.

## v3.0.43 · 30/11/2026
- 🛠️ Corrigido: o aviso de versão nova ("→ ... disponível") ficava por cima do botão VERSÕES. Agora aparece embaixo da versão instalada, que também não diz mais "a mais recente" quando já saiu outra.
- 🦊 NOVO port (em teste): FOXHOUND, para placas NVIDIA RTX, com DLSS e Frame Generation. O autor mediu 30 FPS estáveis numa RTX 4070 SUPER em 1440p. O launcher baixa, atualiza e guarda as versões como nos outros ports; CONFIGURAR e PRÉ-COMPILAR abrem a janela de opções do próprio foxhound. Os saves e o cache ficam separados dos outros ports. Para DLSS, ele pede o Streamline da NVIDIA (a janela dele explica onde baixar).
- 🎮 MOD MENU (EM TESTE): o botão agora avisa que ainda está em teste. O Menu do Rafa ganhou categorias de veículos (Supercarros, Motos, Helicópteros...), atalhos (F5 cria veículo, F7 tira o procurado, F8 nunca procurado, F9 invencível), aviso na tela a cada ação, LB/RB para andar rápido nas listas e um Diagnóstico em Configurações, que testa as opções e ajuda a gente a consertar o que falhar.

## v3.0.41 · 30/11/2026
- 🎮 NOVO (em teste): botão MOD MENU ao lado do JOGAR, no Victory NVIDIA e no RAZDA4A XEN. Um clique baixa e liga o Menu do Rafa (modo história), todo em português: invencível, vida cheia, nunca procurado, munição infinita, criar veículos (327 modelos), teleporte, hora, clima, trânsito e mais. Abre com F4 ou, no controle, RB + seta para a esquerda (setas andam, A escolhe, B volta). O JOGAR normal continua sem mods. As opções ainda não confirmadas ficam em Configurações > Opções em teste.

## v3.0.40 · 30/11/2026
- 🛠️ Corrigido: o launcher podia fechar sozinho no meio do download do presente.
- 🛠️ Corrigido: escolher "Este Computador", uma biblioteca ou um celular na janela de pastas fechava o launcher. Agora ele só avisa para escolher uma pasta de um disco.
- 💬 Windows antigo, ou o launcher rodando por Wine/Proton (Linux, Steam Deck): em vez de fechar sem explicar, ele avisa que precisa do Windows 10 ou 11.

## v3.0.38 · 30/11/2026
- 🧭 Barra de cima mais limpa: as ferramentas ficam num grupo só e minimizar, maximizar e fechar ficam sempre no mesmo lugar (o X não anda mais quando muda o número de online).
- 🖥️ Tela cheia sem zoom gigante: o launcher cresce um pouco para ficar confortável de ler e usa o resto da tela como espaço, com tudo bem posicionado.

## v3.0.37 · 29/11/2026
- ✅ "Seu PC está pronto?": ao lado de "Sua placa", o launcher confere a sua máquina para o port escolhido (placa com mesh shaders, memória virtual, espaço livre, pasta do jogo) e mostra o que falta, com um botão que resolve ou leva direto ao lugar certo. Se algo vai impedir o jogo de abrir, ele avisa antes de você clicar em JOGAR.
- 🔧 Erros com botão de ação: falta de memória abre o ajuste da memória virtual, antivírus abre a tela de liberar o arquivo, driver que travou sugere outra versão. Sem precisar procurar onde fica.
- 🗂️ Corrigido o erro "inside the VIctory source tree" ao compilar os shaders: acontecia quando o código-fonte de um port ficava extraído na pasta do jogo. O launcher agora encontra o arquivo que causa isso e apaga com um clique.
- ⭐ Recomendado para a sua placa: em CONFIGURAR aparece a configuração que mais rende FPS em PCs com a mesma placa jogando pelo launcher. Um clique em APLICAR e pronto.
- ⚠️ Versão com problema: se muita gente está caindo ou não conseguindo abrir na versão que você tem, o launcher avisa e oferece trocar pela que está funcionando melhor.
- 🧩 Ports separados de verdade: Victory, sixmoon, cool_fox e RAZDA4A XEN não recebem mais as opções uns dos outros. Uma configuração deixada no Windows para um port não muda mais o outro.
- 🛟 Launcher incompleto (download que falhou ou arquivo bloqueado pelo antivírus)? Em vez de fechar sem explicar, ele avisa e oferece baixar a versão completa.

## v3.0.36 · 29/11/2026
- 📊 FPS da sua placa ainda mais confiável: o launcher espera 3 minutos depois que o jogo abre (passa a abertura, o menu e a primeira compilação de shaders) e ignora menus, pausa e números impossíveis. Nada de "300 FPS" de menu na conta.

## v3.0.35 · 29/11/2026
- 🛠️ Corrigido: o launcher podia fechar com erro ao ser aberto de novo enquanto ainda estava fechando.
- 🛡️ Antivírus bloqueou um arquivo do port? O launcher agora explica como liberar (é falso positivo comum). E quando a placa "para de responder" (device removed), sugere testar uma versão anterior em VERSÕES.
- 📊 O FPS da sua placa ("~48 FPS" embaixo de "Sua placa") agora é medido só com você jogando de verdade: janela do jogo na frente, mexendo no teclado, mouse ou controle, e fora de menus e telas de carregamento.

## v3.0.34 · 29/11/2026
- 🎮 Launcher no controle (Xbox, ou qualquer um pelo Steam ou DS4Windows): o direcional anda entre as opções (com destaque rosa), A escolhe e B volta. Na tela principal: ☰ joga, Y abre as configurações, X as versões, ⧉ as pastas e LB/RB trocam o port. A legenda dos botões aparece embaixo quando você usa o controle.
- 🖥️ Janela do tamanho que você quiser: puxe pelas bordas, maximize (botão ou clique duplo lá em cima) ou F11 para tela cheia. Tudo cresce junto, fica legível de longe (bom para jogar na TV) e abre do jeito que você deixou.
- 🔤 Textos conferidos em todas as telas e idiomas (português, inglês, espanhol e russo) e em vários tamanhos de janela: nenhum passa do espaço ou fica por cima de um botão.
- 🎮 Modo jogo: enquanto você joga, o launcher fica perto do relógio sem tirar nada do jogo. Ele para as animações e as buscas, devolve a memória ao Windows e usa prioridade mínima (o jogo sempre passa na frente). Com ou sem o launcher aberto, o jogo roda igual.
- 📊 Embaixo de "Sua placa": quantos PCs com a mesma placa já jogaram o port escolhido e o FPS médio deles. É a conta real de quem joga pelo launcher (o FPS vem do próprio jogo, lido sem mexer nele).
- 🩺 Erros conhecidos explicados: falta de memória, placa sem suporte (GTX 10 / RX 5000 e mais antigas), driver de vídeo que travou e arquivo faltando. O launcher diz o que fazer em vez de só falhar.

## v3.0.33 · 29/11/2026
- ⚡ O número de online e jogando agora atualiza na hora (antes, a cada minuto): entrou, saiu, abriu ou fechou o jogo, todo mundo vê em seguida.
- ⭐ As estrelas do GitHub agora atualizam na hora, iguais para todo mundo.

## v3.0.32 · 29/11/2026
- 🟢 Lá em cima, ao lado das estrelas: quantos estão com o launcher aberto e quantos estão jogando agora (passe o mouse para ver em cada port). Para contar quem está jogando, o launcher fica perto do relógio enquanto o jogo roda e sai sozinho quando ele fecha.
- 💬 Botão do Discord da comunidade na barra de cima.
- 📨 Quando o jogo não abre, cai, ou o launcher dá erro, o fim do log vai sozinho para a equipe no Discord (sem o seu nome de usuário). Dá para desligar em PASTAS.
- 🔴 AMD também no VERSÕES: dá para escolher a wave do RAZDA4A XEN (15, 14, 13, 11, 7...) e fixar uma anterior se a nova não abrir o jogo. O launcher guarda um backup da última versão de cada wave.

## v3.0.31 · 29/11/2026
- 📌 Botão VERSÕES (Victory, sixmoon e cool_fox): uma versão nova não abre o jogo? Escolha uma anterior que funcionava. O launcher instala essa e não troca sozinho até você clicar em VOLTAR PARA A MAIS RECENTE. Mostra também as versões guardadas no backup do launcher, mesmo as que o autor apagou.

## v3.0.30 · 29/11/2026
- 🦊 COOL FOX: o PRÉ-COMPILAR podia terminar com "✓ Pronto" sem montar nada (quando o jogo fechava antes de salvar a lista do que usou). Agora ele monta tudo o que o jogo já anotou, e enquanto lê os arquivos do jogo avisa que pode levar uns minutos.

## v3.0.29 · 29/11/2026
- 🔴 AMD: o RAZDA atualizou o RAZDA4A XEN para a Wave 14 (mais estável, menos memória e portas e carros sem bugs). O launcher baixa sozinho, é só abrir. Agora são dois perfis, Principal (12 GB ou mais) e Modo seguro (8 GB), e a geração de quadros vem desligada (menos atraso; dá para ligar na ⚙). Quem usava Máximo FPS, Pouca memória ou CBV passa para o Principal.
- 🛠️ Save de 70%: não troca mais as suas configurações do jogo (brilho, HDR, imagem, controles) pelas de quem gravou o save. Com as de outro PC, o jogo podia carregar com a tela preta (só o som). Quem teve tela preta: clique em USAR ESTE SAVE de novo.

## v3.0.28 · 29/11/2026
- 🛠️ Corrigido: no sixmoon com a pasta mudada (instalar onde quiser ou PASTAS), o jogo gravava e procurava os saves na pasta padrão, então o save de 70% e o restaurar não apareciam. Agora tudo vai para a pasta escolhida, e os saves que tinham ficado na padrão são trazidos sozinhos (o que estava na escolhida vira backup).
- 🦊 COOL FOX com todas as opções na ⚙: tamanho da janela, qualidade das texturas (menos memória de vídeo), luz indireta, neblina, ray tracing do jogo, otimizações extras, modo seguro (para quando o jogo cai), um controle só e painel de estatísticas. E TECLAS E MOUSE mostra as teclas dele (fixas; ele não lê o mouse).

## v3.0.27 · 29/11/2026
- 🦊 Novo port: COOL FOX, para NVIDIA e AMD. Escolhe sozinho o perfil da sua placa (4 GB, 8 GB, AMD 16 GB+, RTX 5070 Ti), e na ⚙ dá para mudar o perfil, o limite de FPS (30, 60 ou 120), a resolução e a escala. Tem PRÉ-COMPILAR e guarda os saves separados dos do Victory NVIDIA.
- 🎛️ Os botões NVIDIA, AMD, SIXMOON e COOL FOX agora têm o mesmo tamanho.

## v3.0.26 · 29/11/2026
- 🛠️ Corrigido: o save de 70% (e o restaurar) não aparecia no jogo em quem tem um dump sem o MicrosoftGame.config (vários repacks). Agora o save vai para a mesma pasta que o jogo usa com o seu dump. Quem já tinha usado, é só clicar em USAR ESTE SAVE de novo.

## v3.0.25 · 29/11/2026
- 🛠️ Corrigido: "Sua placa" podia mostrar uma placa que já foi tirada do PC (ex.: GTX 1060 no lugar da RTX 4060). Agora mostra só as placas que estão no PC.

## v3.0.24 · 29/11/2026
- 🛠️ Corrigido: a pasta dos saves escolhida à mão valia para todos os ports. Agora cada port (Victory, sixmoon, XEN) tem a sua, e o save pronto, o restaurar e o backup do JOGAR mexem só no port escolhido.

## v3.0.23 · 29/11/2026
- 🚨 Abertura com sirene e giroflex (vermelho e azul). Tem botão SEM SOM e o NÃO MOSTRAR MAIS de sempre.
- 📰 Esta tela: o que mudou em cada versão nova. Para ver de novo, clique no número da versão lá em cima.
- 🎁 Download do presente mais rápido: o launcher não lota mais a sua internet enviando, usa sempre a mesma porta e continua de onde parou sem conferir tudo de novo.
- 🧲 Prefere o uTorrent ou o qBittorrent? Na tela do presente: ABRIR NO MEU APP e, quando terminar, JÁ BAIXEI. O launcher confere tudo e põe os arquivos no lugar certo.
- 🧹 O botão CONFIGURAR ficou alinhado com o cartão de baixo.
