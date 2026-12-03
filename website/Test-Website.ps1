[CmdletBinding()]
param(
    [string]$SiteRoot = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
$site = (Resolve-Path -LiteralPath $SiteRoot).Path
$baseUrl = 'https://ldprojectteam.github.io/Vellum/'
$errors = [System.Collections.Generic.List[string]]::new()
$titles = @{}
$descriptions = @{}
$canonicals = @{}

function Add-Error([string]$message) {
    $errors.Add($message)
}

function Get-RelativeSitePath([string]$fullName) {
    $relative = $fullName.Substring($site.Length).TrimStart([char[]]@('\', '/'))
    return ($relative -replace '\\', '/')
}

function Get-ExpectedCanonical([string]$relative) {
    if ($relative -eq 'index.html') {
        return $baseUrl
    }
    if ($relative.EndsWith('/index.html')) {
        return $baseUrl + $relative.Substring(0, $relative.Length - 'index.html'.Length)
    }
    return $baseUrl + $relative
}

function Get-SitePathFromUrl([string]$url) {
    if (-not $url.StartsWith($baseUrl, [StringComparison]::Ordinal)) {
        return $null
    }
    $relative = $url.Substring($baseUrl.Length)
    if ([string]::IsNullOrEmpty($relative)) {
        return 'index.html'
    }
    if ($relative.EndsWith('/')) {
        return $relative + 'index.html'
    }
    return $relative
}

$requiredFiles = @(
    'index.html',
    'download.html',
    'changelog.html',
    'support.html',
    'robots.txt',
    'sitemap.xml',
    'en/index.html',
    'en/download.html',
    'en/changelog.html',
    'en/support.html',
    'uk/index.html',
    'uk/download.html',
    'uk/changelog.html',
    'uk/support.html',
    'assets/vellum-og.jpg',
    'assets/vellum-logo.png',
    'assets/vellum-icon-192.png',
    'assets/vellum-catalog.png',
    'vellum.ico'
)
foreach ($relative in $requiredFiles) {
    $path = Join-Path $site $relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        Add-Error "Missing required file: $relative"
    }
}

$keyFiles = @(Get-ChildItem -LiteralPath $site -File -Filter '*.txt' | Where-Object { $_.BaseName -match '^[a-f0-9]{32}$' })
if ($keyFiles.Count -eq 0) {
    Add-Error 'Missing a 32-character IndexNow key file in the site root.'
}
foreach ($keyFile in $keyFiles) {
    $keyContent = (Get-Content -LiteralPath $keyFile.FullName -Raw).Trim()
    if ($keyContent -ne $keyFile.BaseName) {
        Add-Error "IndexNow key file content does not match its name: $($keyFile.Name)"
    }
}

$htmlFiles = @(Get-ChildItem -LiteralPath $site -Recurse -File -Filter '*.html' | Where-Object { $_.Name -notmatch '^google[0-9a-f]+\.html$' } | Sort-Object FullName)
if ($htmlFiles.Count -eq 0) {
    throw "No HTML files found under $site"
}

foreach ($file in $htmlFiles) {
    $relative = Get-RelativeSitePath $file.FullName
    $html = Get-Content -LiteralPath $file.FullName -Raw
    $label = if ($relative) { $relative } else { $file.Name }

    if ($html -notmatch '(?is)<!doctype html>') {
        Add-Error "$label is missing a doctype."
    }

    $langMatch = [regex]::Match($html, '(?is)<html\b[^>]*\blang="([^"]+)"')
    if (-not $langMatch.Success -or [string]::IsNullOrWhiteSpace($langMatch.Groups[1].Value)) {
        Add-Error "$label is missing the html lang attribute."
    }

    $titleMatches = [regex]::Matches($html, '(?is)<title>(.*?)</title>')
    if ($titleMatches.Count -ne 1) {
        Add-Error "$label must contain exactly one title element."
    } else {
        $title = [System.Net.WebUtility]::HtmlDecode($titleMatches[0].Groups[1].Value.Trim())
        if ([string]::IsNullOrWhiteSpace($title)) {
            Add-Error "$label has an empty title."
        } elseif ($titles.ContainsKey($title)) {
            Add-Error "$label duplicates the title used by $($titles[$title]): $title"
        } else {
            $titles[$title] = $label
        }
    }

    $descriptionMatches = [regex]::Matches($html, '(?is)<meta\s+name="description"\s+content="([^"]*)"')
    if ($descriptionMatches.Count -ne 1) {
        Add-Error "$label must contain exactly one meta description."
    } else {
        $description = [System.Net.WebUtility]::HtmlDecode($descriptionMatches[0].Groups[1].Value.Trim())
        if ([string]::IsNullOrWhiteSpace($description)) {
            Add-Error "$label has an empty meta description."
        } elseif ($descriptions.ContainsKey($description)) {
            Add-Error "$label duplicates the description used by $($descriptions[$description])."
        } else {
            $descriptions[$description] = $label
        }
    }

    $canonicalMatches = [regex]::Matches($html, '(?is)<link\s+rel="canonical"\s+href="([^"]+)"')
    if ($canonicalMatches.Count -ne 1) {
        Add-Error "$label must contain exactly one canonical link."
    } else {
        $canonical = $canonicalMatches[0].Groups[1].Value.Trim()
        $expectedCanonical = Get-ExpectedCanonical $relative
        if ($canonical -ne $expectedCanonical) {
            Add-Error "$label canonical is '$canonical' but expected '$expectedCanonical'."
        }
        if ($canonicals.ContainsKey($canonical)) {
            Add-Error "$label duplicates the canonical used by $($canonicals[$canonical]): $canonical"
        } else {
            $canonicals[$canonical] = $label
        }
    }

    $robotsMatch = [regex]::Match($html, '(?is)<meta\s+name="robots"\s+content="([^"]+)"')
    if (-not $robotsMatch.Success -or $robotsMatch.Groups[1].Value -notmatch '(?i)\bindex\b') {
        Add-Error "$label must allow indexing with a robots meta tag."
    }

    $h1Matches = [regex]::Matches($html, '(?is)<h1\b[^>]*>(.*?)</h1>')
    if ($h1Matches.Count -ne 1) {
        Add-Error "$label must contain exactly one h1 element."
    } elseif ([string]::IsNullOrWhiteSpace(([regex]::Replace($h1Matches[0].Groups[1].Value, '<[^>]+>', '')).Trim())) {
        Add-Error "$label has an empty h1 element."
    }

    foreach ($tag in @('og:title', 'og:description', 'og:url', 'og:image')) {
        if ($html -notmatch [regex]::Escape("property=`"$tag`"")) {
            Add-Error "$label is missing $tag."
        }
    }
    foreach ($tag in @('twitter:card', 'twitter:title', 'twitter:description', 'twitter:image')) {
        if ($html -notmatch [regex]::Escape("name=`"$tag`"")) {
            Add-Error "$label is missing $tag."
        }
    }

    $alternates = [regex]::Matches($html, '(?is)<link\s+rel="alternate"\s+hreflang="([^"]+)"\s+href="([^"]+)"')
    if ($alternates.Count -lt 4) {
        Add-Error "$label must contain ru, en, uk and x-default hreflang links."
    }
    $alternateLanguages = @($alternates | ForEach-Object { $_.Groups[1].Value })
    foreach ($language in @('ru', 'en', 'uk', 'x-default')) {
        if ($alternateLanguages -notcontains $language) {
            Add-Error "$label is missing the $language hreflang link."
        }
    }
    foreach ($alternate in $alternates) {
        $alternateUrl = $alternate.Groups[2].Value.Trim()
        $alternatePath = Get-SitePathFromUrl $alternateUrl
        if ($null -eq $alternatePath) {
            Add-Error "$label has an hreflang URL outside the canonical site: $alternateUrl"
        } elseif (-not (Test-Path -LiteralPath (Join-Path $site $alternatePath) -PathType Leaf)) {
            Add-Error "$label hreflang points to a missing page: $alternateUrl"
        }
    }

    $jsonLdBlocks = [regex]::Matches($html, '(?is)<script\s+type="application/ld\+json">(.*?)</script>')
    if ($jsonLdBlocks.Count -eq 0) {
        Add-Error "$label has no JSON-LD structured data."
    }
    foreach ($block in $jsonLdBlocks) {
        try {
            $data = $block.Groups[1].Value | ConvertFrom-Json
            if ($null -eq $data.'@context' -or $data.'@context' -notmatch 'schema.org') {
                Add-Error "$label JSON-LD is missing the schema.org @context."
            }
            if ($null -eq $data.'@graph' -and $null -eq $data.'@type') {
                Add-Error "$label JSON-LD has neither @graph nor @type."
            }
        } catch {
            Add-Error "$label has invalid JSON-LD: $($_.Exception.Message)"
        }
    }

    foreach ($image in [regex]::Matches($html, '(?is)<img\b[^>]*>')) {
        if ($image.Value -notmatch '(?i)\balt=') {
            Add-Error "$label has an img element without an alt attribute."
        }
    }

    $linkMatches = [regex]::Matches($html, '(?is)(?:href|src)="([^"]+)"')
    foreach ($link in $linkMatches) {
        $href = [System.Net.WebUtility]::HtmlDecode($link.Groups[1].Value.Trim())
        if ([string]::IsNullOrWhiteSpace($href)) { continue }
        if ($href -match '^(?:https?:|mailto:|tel:|data:|javascript:|#)') { continue }
        $pathPart = ($href -split '#')[0]
        $pathPart = ($pathPart -split '\?')[0]
        if ([string]::IsNullOrWhiteSpace($pathPart)) { continue }
        if ($pathPart -like 'downloads/*' -or $pathPart -like '*/downloads/*') { continue }

        if ($pathPart.StartsWith('/')) {
            $relativeTarget = $pathPart.TrimStart('/')
            if ($relativeTarget.StartsWith('Vellum/')) {
                $relativeTarget = $relativeTarget.Substring('Vellum/'.Length)
            }
            $target = Join-Path $site $relativeTarget
        } else {
            $target = Join-Path $file.DirectoryName $pathPart
        }
        $target = [IO.Path]::GetFullPath($target)
        if (Test-Path -LiteralPath $target -PathType Container) {
            $target = Join-Path $target 'index.html'
        }
        if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
            Add-Error "$label has a broken local link: $href"
        }
    }
}

$sitemapPath = Join-Path $site 'sitemap.xml'
if (Test-Path -LiteralPath $sitemapPath -PathType Leaf) {
    try {
        [xml]$sitemap = Get-Content -LiteralPath $sitemapPath -Raw
        $namespace = New-Object System.Xml.XmlNamespaceManager($sitemap.NameTable)
        $namespace.AddNamespace('sm', 'http://www.sitemaps.org/schemas/sitemap/0.9')
        $namespace.AddNamespace('xhtml', 'http://www.w3.org/1999/xhtml')
        $sitemapUrls = @{}
        foreach ($urlNode in $sitemap.SelectNodes('//sm:url', $namespace)) {
            $loc = $urlNode.SelectSingleNode('sm:loc', $namespace).InnerText.Trim()
            if ($sitemapUrls.ContainsKey($loc)) {
                Add-Error "sitemap.xml contains a duplicate URL: $loc"
            }
            $sitemapUrls[$loc] = $true

            $alternateNodes = @($urlNode.SelectNodes('xhtml:link', $namespace))
            if ($alternateNodes.Count -lt 4) {
                Add-Error "sitemap.xml entry has fewer than four hreflang alternates: $loc"
            }
            $sitemapPathForUrl = Get-SitePathFromUrl $loc
            if ($null -eq $sitemapPathForUrl -or -not (Test-Path -LiteralPath (Join-Path $site $sitemapPathForUrl) -PathType Leaf)) {
                Add-Error "sitemap.xml points to a missing page: $loc"
            }
        }

        foreach ($canonical in $canonicals.Keys) {
            if (-not $sitemapUrls.ContainsKey($canonical)) {
                Add-Error "sitemap.xml is missing the canonical page: $canonical"
            }
        }
        foreach ($loc in $sitemapUrls.Keys) {
            if (-not $canonicals.ContainsKey($loc)) {
                Add-Error "sitemap.xml contains a URL that is not the canonical of any page: $loc"
            }
        }
    } catch {
        Add-Error "sitemap.xml is not valid XML: $($_.Exception.Message)"
    }
}

$robotsPath = Join-Path $site 'robots.txt'
if (Test-Path -LiteralPath $robotsPath -PathType Leaf) {
    $robots = Get-Content -LiteralPath $robotsPath -Raw
    if ($robots -notmatch [regex]::Escape("Sitemap: ${baseUrl}sitemap.xml")) {
        Add-Error 'robots.txt does not reference the canonical sitemap URL.'
    }
    if ($robots -match '(?im)^\s*Disallow:\s*/\s*$') {
        Add-Error 'robots.txt blocks the entire site.'
    }
    if ($robots -notmatch '(?im)^\s*Allow:\s*/\s*$') {
        Add-Error 'robots.txt does not explicitly allow the site.'
    }
}

if ($errors.Count -gt 0) {
    Write-Host "SEO checks failed with $($errors.Count) error(s):" -ForegroundColor Red
    foreach ($errorMessage in $errors) {
        Write-Host "  - $errorMessage" -ForegroundColor Red
    }
    exit 1
}

Write-Host "SEO checks passed: $($htmlFiles.Count) pages, $($titles.Count) unique titles, $($canonicals.Count) canonical URLs." -ForegroundColor Green
Write-Host "Sitemap and robots.txt validated."
