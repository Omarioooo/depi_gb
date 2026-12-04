package org.example;

import java.util.Collection;
import java.util.List;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.http.HttpMethod;
import org.springframework.security.config.annotation.web.builders.HttpSecurity;
import org.springframework.security.config.http.SessionCreationPolicy;
import org.springframework.security.core.GrantedAuthority;
import org.springframework.security.core.authority.SimpleGrantedAuthority;
import org.springframework.security.oauth2.core.DelegatingOAuth2TokenValidator;
import org.springframework.security.oauth2.core.OAuth2Error;
import org.springframework.security.oauth2.core.OAuth2TokenValidatorResult;
import org.springframework.security.oauth2.jwt.*;
import org.springframework.security.oauth2.server.resource.authentication.JwtAuthenticationConverter;
import org.springframework.security.web.SecurityFilterChain;

/**
 * Mirrors DepiGb.Shared's AddDepiAuth: Keycloak JWTs, realm roles, and the two policies.
 * ManageRecords = manager; OperateInventory = manager or staff. system_administrator gets no business access.
 */
@Configuration
public class SecurityConfig {
    private static final String ORDERS = "/api/purchase-orders";

    @Bean
    SecurityFilterChain security(HttpSecurity http) throws Exception {
        var converter = new JwtAuthenticationConverter();
        converter.setPrincipalClaimName("preferred_username");
        converter.setJwtGrantedAuthoritiesConverter(SecurityConfig::realmRoles);

        return http
                .csrf(c -> c.disable())
                .sessionManagement(s -> s.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .authorizeHttpRequests(a -> a
                        .requestMatchers("/health", "/metrics", "/error").permitAll()
                        .requestMatchers(HttpMethod.POST, ORDERS, ORDERS + "/*/approve", ORDERS + "/*/cancel").hasRole("manager")
                        .requestMatchers("/api/**").hasAnyRole("manager", "staff")
                        .anyRequest().denyAll())
                .oauth2ResourceServer(o -> o
                        .jwt(j -> j.jwtAuthenticationConverter(converter))
                        .authenticationEntryPoint((req, res, e) -> writeError(res, 401, "unauthorized", "Authentication is required.")))
                .exceptionHandling(e -> e
                        .authenticationEntryPoint((req, res, ex) -> writeError(res, 401, "unauthorized", "Authentication is required."))
                        .accessDeniedHandler((req, res, ex) -> writeError(res, 403, "forbidden", "You do not have permission to perform this operation.")))
                .build();
    }

    @Bean
    JwtDecoder jwtDecoder(
            @Value("${keycloak.base-url}") String baseUrl,
            @Value("${keycloak.realm}") String realm,
            @Value("${keycloak.audience}") String audience,
            @Value("${keycloak.issuer:}") String issuer) {
        var realmUrl = baseUrl.replaceAll("/+$", "") + "/realms/" + realm;
        var decoder = NimbusJwtDecoder.withJwkSetUri(realmUrl + "/protocol/openid-connect/certs").build();
        var audienceCheck = (org.springframework.security.oauth2.core.OAuth2TokenValidator<Jwt>) jwt ->
                jwt.getAudience() != null && jwt.getAudience().contains(audience)
                        ? OAuth2TokenValidatorResult.success()
                        : OAuth2TokenValidatorResult.failure(new OAuth2Error("invalid_token", "Wrong audience.", null));
        decoder.setJwtValidator(new DelegatingOAuth2TokenValidator<>(
                JwtValidators.createDefaultWithIssuer(issuer.isBlank() ? realmUrl : issuer.replaceAll("/+$", "")), audienceCheck));
        return decoder;
    }

    /** Flattens Keycloak's realm_access.roles into ROLE_ authorities. */
    static Collection<GrantedAuthority> realmRoles(Jwt jwt) {
        var access = jwt.getClaimAsMap("realm_access");
        if (access == null || !(access.get("roles") instanceof Collection<?> roles)) return List.of();
        return roles.stream().map(r -> (GrantedAuthority) new SimpleGrantedAuthority("ROLE_" + r)).toList();
    }

    private static void writeError(jakarta.servlet.http.HttpServletResponse res, int status, String code, String message)
            throws java.io.IOException {
        res.setStatus(status);
        res.setContentType("application/json");
        if (status == 401) res.setHeader("WWW-Authenticate", "Bearer");
        res.getWriter().write("{\"code\":\"" + code + "\",\"message\":\"" + message + "\"}");
    }
}
