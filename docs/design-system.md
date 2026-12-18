# Design System da RapidWiki

Na pasta `RapidWiki.Frontend`, execute `npm ci` e `npm run dev -- --host 127.0.0.1`. Abra `/design-system/` na porta informada pelo Vite. A página tem entrada HTML própria, usa dados fictícios e funciona sem sessão ou API. O build padrão parte de `index.html` e exclui a demonstração e seus recursos.

Para revisar, alterne o tema no topo, navegue com Tab, envie o formulário em branco, corrija os campos e salve o exemplo. Na tabela, ordene, filtre, pagine e confira o estado vazio. Abra a confirmação, feche com Esc e confira o retorno do foco. No celular, o conteúdo da página deve caber no viewport. A tabela mantém as colunas em uma região com rolagem própria.

## Fundamentos

Importe `@/design-system/theme.css` e aplique `data-rw-theme="light"` ou `data-rw-theme="dark"` ao contêiner da superfície que usa as primitivas. O escopo fornece tokens semânticos `--rw-*`, tipografia, esquema de cor para controles nativos e foco visível. Obtenha o valor do tema pelo `useTheme`, que usa a preferência persistida da aplicação.

- Use `--rw-canvas` no plano principal, `--rw-surface` em painéis e `--rw-surface-subtle` em agrupamentos e estados de baixa ênfase.
- Use `--rw-border` para separadores e `--rw-border-control` quando a borda identifica um controle.
- Use `--rw-text`, `--rw-text-secondary` e `--rw-text-muted` conforme a hierarquia. Reserve `--rw-link` para ações de texto.
- Use `--rw-primary` para a ação principal e as cores de estado em conjunto com rótulos ou ícones.
- Use Inter no corpo e Space Grotesk nos títulos. As fontes variáveis locais contêm o subconjunto latino e os pesos 400 a 700. Consulte as licenças OFL em `src/design-system/fonts`.
- Use os tokens de espaçamento, raio e duração antes de adicionar valores locais. O tema respeita a preferência por movimento reduzido.

## Componentes

| Componente | Uso |
| --- | --- |
| `Button` | Escolha entre primário, secundário, texto e destrutivo. Botões só com ícone precisam de nome acessível. Use `disabled` quando a ação estiver indisponível e `loading` durante processamento. O carregamento mantém o foco e bloqueia a ativação. Proteja também o handler de envio contra chamadas repetidas. |
| `Field`, `Input`, `Textarea`, `Select`, `Checkbox` | Passe as propriedades fornecidas por `Field` ao controle para associar rótulo, dica e erro. Na validação de envio, leve o foco ao primeiro campo inválido. Use `readOnly` para valores que podem ser consultados e copiados. |
| `DataTable`, `Pagination` | Use legenda, cabeçalhos com `scope` e `aria-sort` na coluna em ordenação. O módulo controla consulta, estado vazio, página e contagem. |
| `Badge`, `Callout`, `EmptyState` | Nomeie o estado no texto. Use uma região de status persistente para feedback assíncrono, ou alerta para falhas que exigem atenção imediata. Aproveite `useToast` e `getOperationError` para ações dos módulos existentes. |
| `ConfirmDialog`, `ActionMenu` | Usam Alert Dialog do Base UI e Dropdown Menu do Radix. Informe como `container` um elemento dentro da superfície temática para que o portal herde os tokens. A confirmação oferece Cancelar como foco inicial. O callback da confirmação dispara a ação e fecha a janela. Use a composição de Base UI do módulo caso a confirmação precise aguardar a resposta de rede antes de fechar. |

Antes de consumir essas primitivas em um módulo, verifique o fluxo com teclado, zoom, temas, rótulos, validação, permissões e viewport estreito. Para regressão dos tokens de contraste, execute `node --test tests/design-system-contrast.test.mjs` em `RapidWiki.Frontend`.

[Abrir o guia do frontend](frontend.md)
