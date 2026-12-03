# Vellum SEO operations

This document describes the SEO layer of the Vellum website and the steps that still require the site owner.

## Site structure

The public site is published at **https://ldprojectteam.github.io/Vellum/**.

| Language | Language code | Home | Download | Releases | Help |
| --- | --- | --- | --- | --- | --- |
| Russian | `ru` | `/` | `/download.html` | `/changelog.html` | `/support.html` |
| English | `en` | `/en/` | `/en/download.html` | `/en/changelog.html` | `/en/support.html` |
| Ukrainian | `uk` | `/uk/` | `/uk/download.html` | `/uk/changelog.html` | `/uk/support.html` |

Every page is static HTML with its own title, meta description, canonical URL, `hreflang` alternates, Open Graph / Twitter metadata and JSON-LD. The old `?lang=en` and `?lang=ua` links redirect to the static language pages.

## What is already automated

- `sitemap.xml` contains all 12 language pages with `hreflang` alternates.
- `robots.txt` allows crawling and points to the sitemap.
- The home page exposes `SoftwareApplication`, `WebSite`, `Organization` and `WebPage` structured data.
- Download, releases and help pages expose `WebPage`, `BreadcrumbList` and, where relevant, `SoftwareApplication` or `FAQPage` data.
- The Website workflow injects Search Console / Bing verification tags when repository variables are present.
- The Website workflow validates SEO output before deployment: titles, descriptions, canonicals, H1s, Open Graph, hreflang, JSON-LD, sitemap, robots.txt and local links.
- The workflow updates static version fallbacks and `softwareVersion` from the published GitHub Release.
- After deployment the workflow verifies public URLs and submits all pages to IndexNow.

## Google Search Console

> The HTML verification tag is already present on every page, and the `GOOGLE_SITE_VERIFICATION` repository variable is set for the current property. The HTML-file verification method was replaced by the meta tag.

1. Open <https://search.google.com/search-console/>.
2. Add a **URL prefix** property for `https://ldprojectteam.github.io/Vellum/`.
3. Choose **HTML tag** verification. Copy only the `content` value from the tag.
4. In GitHub, open **Settings → Secrets and variables → Actions → Variables** and create:
   - `GOOGLE_SITE_VERIFICATION` — the copied content value.
5. Run the **Website** workflow manually (**Actions → Website → Run workflow**) or push a website change.
6. Return to Search Console and click **Verify**. The meta tag is now present on every page.
7. Open **Sitemaps** and submit:
   - `https://ldprojectteam.github.io/Vellum/sitemap.xml`
8. Use **URL Inspection** to request indexing for the home page and the main download page in each language.

## Bing Webmaster Tools and DuckDuckGo

DuckDuckGo does not have a separate webmaster console; it uses the Bing index. A healthy Bing property is therefore the practical route for DuckDuckGo.

1. Open <https://www.bing.com/webmasters/>.
2. Add the site `https://ldprojectteam.github.io/Vellum/`.
3. Choose **HTML meta tag** verification. Copy only the `content` value from the `msvalidate.01` tag.
4. In GitHub, create the repository variable:
   - `BING_SITE_VERIFICATION` — the copied content value.
5. Run the **Website** workflow again.
6. Verify the site in Bing Webmaster Tools.
7. Submit `https://ldprojectteam.github.io/Vellum/sitemap.xml` under **Sitemaps**.
8. Optionally import the property from Google Search Console, then check **URL Submission** and **Site Explorer**.

## IndexNow

IndexNow is implemented without a secret token. The repository contains a 32-character key file in the site root, for example:

```text
https://ldprojectteam.github.io/Vellum/b3d60a4f7ab265360f33392d72aa6c9b.txt
```

The Website workflow finds that key file automatically, uses it as `keyLocation`, and submits the 12 public pages to `https://api.indexnow.org/indexnow` after a successful deployment. A failed IndexNow request is logged as a warning and does not block the site deployment.

Bing, Yandex and other IndexNow participants can use this signal. Google does not use IndexNow; it relies on the sitemap, internal links and Search Console.

## Structured data checks

Use these tools after deployment:

- Google Rich Results Test: <https://search.google.com/test/rich-results?url=https%3A%2F%2Fldprojectteam.github.io%2FVellum%2F>
- Schema Markup Validator: <https://validator.schema.org/#url=https%3A%2F%2Fldprojectteam.github.io%2FVellum%2F>
- W3C Nu HTML Checker: <https://validator.w3.org/nu/?doc=https%3A%2F%2Fldprojectteam.github.io%2FVellum%2F>

The `SoftwareApplication` data intentionally has no `aggregateRating`, `review` or `offers` values. The project has no verified public ratings or prices, and inventing them would violate both the project data policy and search engine guidelines. As a result, Google may not show a star-rating rich result even though the structured data is valid.

## Repository metadata

The GitHub repository description, homepage and topics are part of the public brand signal. They now describe **Vellum** as a game launcher by **LD Project Team**, point to the official site, and include the topics `vellum`, `vellum-launcher`, `ld-project-team`, `game-launcher`, `game-library`, `windows` and `windows-11`. Keep this metadata accurate and avoid unrelated keyword lists.

## Limitations of a GitHub project site

The site is served from `https://ldprojectteam.github.io/Vellum/`, which is a project path, not the host root. `robots.txt` at `/Vellum/robots.txt` is served correctly, but the host-level file `https://ldprojectteam.github.io/robots.txt` belongs to the organization Pages site, not this repository. Search Console and Bing Webmaster Tools should therefore receive the sitemap URL directly; do not rely only on host-level robots discovery.

## Local checks

```powershell
# Build the production site (requires artifacts/installer for the current version)
powershell -ExecutionPolicy Bypass -File .\website\Build-Website.ps1

# Validate the built site
powershell -ExecutionPolicy Bypass -File .\website\Test-Website.ps1 -SiteRoot .\website\dist

# Serve locally
powershell -ExecutionPolicy Bypass -File .\website\Serve-Website.ps1
```

The `Test-Website.ps1` script also works against the GitHub Actions staging directory:

```powershell
pwsh -File .\website\Test-Website.ps1 -SiteRoot .\_site
```

## Content maintenance

- When changing page content, update the visible text and metadata in all three language versions.
- Update `<lastmod>` in `sitemap.xml` when a page changes materially. Version-only release updates are handled automatically by the workflow.
- Keep the official GitHub repository, releases and download page linked from every language version.
- Do not add hidden text, purchased links, fake reviews, invented ratings or keyword-stuffed paragraphs.
