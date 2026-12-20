---
name: indexacao
description: Colocar um site ou subdomínio novo da Avalia nas buscas (Google, Bing, Yahoo, DuckDuckGo, Yandex) - metadados, imagem de compartilhamento, dados estruturados, robots.txt, sitemap.xml, llms.txt, Search Console e Bing Webmaster. Usar sempre que um site, loja ou página pública nova for ao ar na infra da Avalia (avaliaone.com.br e subdomínios, como one., onenesting.), ao mudar o domínio de um site, ou quando pedirem para "indexar", "aparecer no Google", "SEO" ou "sitemap".
---

# Indexação nas buscas

Todo site público novo na infra da Avalia (VPS, Nginx do Avalia-Sales, domínio
`avaliaone.com.br` e subdomínios) entra nas buscas no mesmo dia em que vai ao
ar. Modelo pronto: o site do Avalia (`~/Avalia`, `SiteController::sitemap`,
`robots`, `llms` e `layouts/site.blade.php`) e a loja do One Nesting
(`produtos/nesting-coreldraw/codigo/src/OneNesting.Loja/wwwroot`).

## 1. No site, antes de publicar

- `<title>` com o produto e o que ele é, até uns 65 caracteres.
- `<meta name="description">` com fato do produto (o que faz, para quem, prazo
  ou preço), até uns 160 caracteres. Texto pela skill `humanizer-pt-br`.
- `<meta name="robots" content="index, follow">` na página pública;
  `noindex` nas páginas de retorno, conta, simulador e link de e-mail.
- `<link rel="canonical">` com o endereço final em https.
- Open Graph: `og:type`, `og:site_name`, `og:locale` (pt_BR), `og:title`,
  `og:description`, `og:url`, `og:image` 1200x630 em JPG (com `?v=` para o
  WhatsApp pegar a nova), `og:image:width/height` e `twitter:card`
  `summary_large_image`.
- Ícone (`rel="icon"`).
- Dados estruturados em JSON-LD: `Organization` da Avalia One (razão social,
  CNPJ, e-mail) e o tipo do que se vende (`Product`, `SoftwareApplication`,
  `LocalBusiness`). Preço que muda (oferta com data) sai da API e não fica
  escrito à mão, senão o resultado da busca mostra preço velho.
- `robots.txt` com `Disallow` das rotas privadas (`/api/`, webhooks, conta,
  retorno de pagamento) e a linha `Sitemap:`. Rota de API que a página lê para
  mostrar conteúdo (preço) leva `Allow:` própria, para o Google renderizar.
- `sitemap.xml` com as páginas públicas e `lastmod`.
- `llms.txt` curto: o que é, o que faz, preço/plano, contato e o endereço.

## 2. Buscadores, logo depois de publicar

Conferir antes: `curl -s -o /dev/null -w "%{http_code}" https://SITE/sitemap.xml`
responde 200.

- **Google Search Console** (conta Google da Avalia, aberta no Chrome): a
  propriedade de domínio `sc-domain:avaliaone.com.br` já cobre todos os
  subdomínios, sem verificação nova. Em Sitemaps, enviar a URL completa
  `https://SUBDOMINIO.avaliaone.com.br/sitemap.xml`; em Inspeção de URL, a home
  e "Solicitar indexação". "Não foi possível buscar" logo depois do envio é
  normal e some na leitura seguinte. Domínio fora de `avaliaone.com.br`
  precisa de propriedade própria (registro TXT no DNS).
- **Bing Webmaster Tools** (vale também para Yahoo e DuckDuckGo): Add a site,
  manual, com a URL do site; verificar pela meta tag
  `<meta name="msvalidate.01" content="...">` na home (publicar, depois
  Verify; a tag fica para sempre). Depois Sitemaps, Submit sitemap.
- **Yandex Webmaster**: precisa de conta Yandex do dono (não há uma ligada);
  quando houver, Add site e verificar pela meta tag `yandex-verification`.

## 3. Registrar

Uma linha no `DEPLOY.md` ou no README do site com o que foi enviado e quando
(sitemap no Google e no Bing, verificação por meta tag), para quem mudar o
domínio refazer.

## Conferir depois

- Uma ou duas semanas: Search Console, Páginas, a home como "Indexada";
  Bing, Sitemaps, status "Success".
- Teste de pré-visualização: colar o link no WhatsApp e ver a imagem e o título.
- Teste de dados estruturados: https://search.google.com/test/rich-results com
  a URL.
