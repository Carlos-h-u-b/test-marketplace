-- =============================================================================
-- Usuários (papéis) do PostgreSQL com privilégio mínimo.
--
-- Rode UMA vez, como administrador do banco, ao criar o ambiente:
--   psql "<conexão de administrador>" \
--     -v banco=velas -v senha_migrador='...' -v senha_app='...' \
--     -f deploy/postgres/papeis.sql
--
-- velas_migrador: dono do esquema "loja". Cria e altera tabelas. Usado só no deploy,
--                 pelo comando "dotnet Velas.Web.dll migrar".
-- velas_app:      usado pela aplicação. Só SELECT/INSERT/UPDATE/DELETE nas tabelas da loja.
--                 Não cria, altera, apaga nem trunca tabelas; não vê outros esquemas.
--
-- Detalhes e motivos em docs/seguranca.md.
-- =============================================================================

\set ON_ERROR_STOP on

-- Ninguém se conecta ao banco sem permissão explícita.
REVOKE ALL ON DATABASE :"banco" FROM PUBLIC;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;

CREATE ROLE velas_migrador LOGIN PASSWORD :'senha_migrador'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS NOINHERIT;

CREATE ROLE velas_app LOGIN PASSWORD :'senha_app'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS NOINHERIT
    CONNECTION LIMIT 60;

GRANT CONNECT ON DATABASE :"banco" TO velas_migrador, velas_app;

-- Esquema da loja, de propriedade do migrador.
CREATE SCHEMA loja AUTHORIZATION velas_migrador;
REVOKE ALL ON SCHEMA loja FROM PUBLIC;
GRANT USAGE ON SCHEMA loja TO velas_app;

-- Toda tabela/sequência criada pelo migrador dá à aplicação apenas leitura e escrita de dados.
ALTER DEFAULT PRIVILEGES FOR ROLE velas_migrador IN SCHEMA loja
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO velas_app;
ALTER DEFAULT PRIVILEGES FOR ROLE velas_migrador IN SCHEMA loja
    GRANT USAGE, SELECT ON SEQUENCES TO velas_app;
ALTER DEFAULT PRIVILEGES FOR ROLE velas_migrador IN SCHEMA loja
    REVOKE EXECUTE ON FUNCTIONS FROM PUBLIC;

-- Histórico de migrações criado antes, pelo administrador, e entregue ao migrador:
-- assim os privilégios padrão acima NÃO se aplicam e a aplicação não consegue ler nem
-- adulterar o histórico.
CREATE TABLE loja.__ef_migracoes (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migracoes PRIMARY KEY (migration_id)
);
ALTER TABLE loja.__ef_migracoes OWNER TO velas_migrador;

-- Limites de sessão: consultas travadas ou transações esquecidas não seguram o banco.
ALTER ROLE velas_app SET search_path = loja;
ALTER ROLE velas_app SET statement_timeout = '30s';
ALTER ROLE velas_app SET idle_in_transaction_session_timeout = '60s';
ALTER ROLE velas_app SET lock_timeout = '10s';
ALTER ROLE velas_migrador SET search_path = loja;
