# Whiplash v2.0 no Launcher do Rafa

## Objetivo

Adicionar o Whiplash v2.0 como padrão para AMD e NVIDIA no Windows, mantendo a versão anterior acessível em VERSÕES. Escolha confirmada pelo usuário em 06/12/2026.

## Fonte inspecionada

Arquivo fornecido: `E:/Downloads/Whiplash v2.0.zip`.

SHA-256: `57376ad6cee13e8119cc3b02121cb4934ec024d95686e184251ce80d64f5bd81`.

O ZIP contém `Whiplash-AMD` com código-fonte e executável novo `whiplash.exe`; `Whiplash-NVIDIA-best/src` com código-fonte e CLI `run`; NVIDIA PCMM somente em binário; e uma variante AMD para Linux. Nenhum executável ou script do ZIP foi executado na investigação.

## Abordagens

1. Adicionar v2.0 como opção de teste, mantendo a atual como padrão: menor exposição inicial, exige escolha manual. Não escolhida.
2. Tornar v2.0 padrão e preservar a anterior em VERSÕES: abordagem escolhida pelo usuário. Exige compatibilidade explícita com ambas as gerações.
3. Substituir os pacotes nas tags antigas: descartada porque perderia o histórico e dificultaria voltar.

## Integração proposta

- Compilar as fontes AMD e NVIDIA best do ZIP em ambiente de build separado, preservar fontes e checksums junto aos pacotes. Não distribuir a variante NVIDIA PCMM sem esclarecer a origem do seu código-fonte.
- Publicar novas tags e assets, sem editar ou apagar as releases `2026.11.29-b1`. Conferir que a ordenação usa a nova como padrão, mesmo com a mudança de numeração de data para 2.0.
- Identificar a geração pelo pacote instalado; conservar os comandos, variáveis VICTORY_* e menu da geração antiga. Na v2, usar WHIPLASH_* e os comandos disponíveis nas fontes novas.
- Adaptar instalação, detecção de processo, configuração e pré-compilação. O NVIDIA best não oferece os antigos comandos `play` e `preload`; não chamá-los na v2. Explicar a preparação disponível em vez de prometer uma etapa inexistente.
- Separar cache e configurações por geração. Preservar o save antigo e preparar migração por cópia, sem sobrescrever progresso já existente na v2. Se o formato não puder ser validado, manter os saves separados e usar a importação/restauração existente.
- Compatibilidade com versões antigas continua testável e disponível em VERSÕES. A v2 exige launcher compatível antes de ser oferecida automaticamente a clientes antigos.
- A integração Linux é uma etapa separada; o Whiplash atual no launcher é Windows. Não alterar o fluxo do xmem nesta mudança.
- Manter intactas as alterações locais de PayPal e os relatórios privados da tarefa anterior.

## Validação

Verificar arquivos e comandos reais das duas fontes; testar seleção de geração, argumentos, caminhos e retorno à versão antiga; compilar o launcher e os ports; inspecionar as telas afetadas. Teste de jogo depende de dump e GPU compatível e não será declarado concluído sem execução real.

## Aprovação e execução

Desenho aprovado pelo usuário em 06/12/2026. Execução direta em worktree isolada, preservando a pasta original. A publicação fica para a entrega conjunta do launcher compatível e dos dois pacotes novos. O aviso de PayPal já solicitado foi preservado no candidato do launcher.
