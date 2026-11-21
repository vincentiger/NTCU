# Footer and public information pages — 2026-11-21
Use static HTML for /sitemap, /accessibility and /privacy, served by explicit ASP.NET endpoints. Existing frontend remains SPA, public links use supported ?help= routes. Footer markup is shared by a checked-in generation script; no changes to admin routes or authentication.
1. Add semantic shared footer and responsive styles, true links, back-to-top focus behavior.
2. Add public/member HTML sitemap, accessibility instructions and explicitly draft privacy policy. Do not invent contacts or claim certification.
3. Add explicit page endpoints and XML sitemap containing only public URLs. Use Site:PublicBaseUrl when deployed; request origin for local preview.
4. Extend frontend help links for home/contact/assistant. Keep existing state and API protections.
5. Build, verify all public routes/XML exclusions, keyboard focus and 390/320px layouts. Document human accessibility testing and policy/contact approvals still needed.
