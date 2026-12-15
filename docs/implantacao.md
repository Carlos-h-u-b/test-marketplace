# Implantação na VPS (Locaweb)

Passo a passo para colocar a loja no ar numa VPS com Docker. Os arquivos ficam em `deploy/producao/`:

| Arquivo | Para quê |
|---|---|
| `compose.yaml` | Os serviços (Caddy, loja, serviço de imagens, PostgreSQL) e as ferramentas (migrações, backup) |
| `Caddyfile` | HTTPS automático e proxy |
| `.env.example` | Modelo das configurações e segredos (o `.env` de verdade nunca vai para o git) |
| `backup.sh` | Backup diário criptografado do banco e das fotos |
| `restaurar-teste.sh` | Teste mensal de restauração do backup |

```
internet ──► Caddy (80/443) ──► loja (8080) ──► PostgreSQL
                    │                 └──────► imagens (API interna 8081)
                    └──── /img ─────► imagens (fotos, 8080)
```

Só o Caddy fica exposto. O banco e o serviço de imagens não são alcançáveis pela internet e não conseguem acessá-la. Detalhes na seção 2.6 de [seguranca.md](seguranca.md).

## 1. Servidor

- Ubuntu Server 24.04 LTS, com pelo menos 2 GB de RAM e 20 GB de disco.
- Entre por SSH com **chave**, não com senha. Depois de testar a chave, desligue o login por senha (`PasswordAuthentication no` em `/etc/ssh/sshd_config`) e reinicie o SSH.

```bash
sudo apt update && sudo apt upgrade -y
sudo apt install -y unattended-upgrades git ufw
sudo dpkg-reconfigure -plow unattended-upgrades    # atualizações de segurança automáticas

sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw allow 443/udp
sudo ufw enable
```

Se o painel da Locaweb tiver firewall próprio, libere nele as mesmas portas: 22, 80 e 443.

**Docker:** instale pelo repositório oficial, seguindo o guia [Install Docker Engine on Ubuntu](https://docs.docker.com/engine/install/ubuntu/). Ele já traz o `docker compose`.

## 2. Código e configuração

```bash
sudo git clone https://github.com/Carlos-h-u-b/test-marketplace.git /opt/velas
cd /opt/velas/deploy/producao
sudo cp .env.example .env
sudo chmod 600 .env
```

Gere os segredos e edite o `.env` (`sudo nano .env`):

```bash
openssl rand -hex 32      # rode 4 vezes: POSTGRES_PASSWORD, VELAS_SENHA_MIGRADOR, VELAS_SENHA_APP, RESTIC_PASSWORD
openssl rand -base64 32   # IMAGENS_SEGREDO
```

**Sem domínio**, use o IP público da VPS (exemplo: 203.0.113.10):

```
ENDERECO_LOJA=203.0.113.10
HOSTS_PERMITIDOS=203.0.113.10
ENDERECO_PUBLICO_FOTOS=https://203.0.113.10/img
ENDERECO_FOTOS=
EMAIL_ACME=seu-email@exemplo.com
```

O Caddy pede ao Let's Encrypt um certificado para o IP. São certificados de 6 dias, renovados sozinhos.

> **Guarde o `RESTIC_PASSWORD` também fora da VPS**, num gerenciador de senhas. Sem ela, nenhum backup pode ser aberto.

## 3. Subir

```bash
cd /opt/velas/deploy/producao
sudo docker compose build
sudo docker compose up -d
sudo docker compose run --rm ferramentas migrar    # cria/atualiza as tabelas
sudo docker compose ps                             # todos "Up"; postgres "healthy"
```

Abra `https://<IP>/health/pronto`. A resposta deve ser `Healthy`.

## 4. Primeiro administrador

1. No site, vá em **Criar conta** e cadastre-se com o seu e-mail e uma senha forte. Enquanto o envio de e-mails não estiver configurado, a tela mostra "Algo deu errado" depois do cadastro. Isso é esperado: a conta foi criada, só o e-mail de confirmação não saiu.
2. No servidor, promova a conta. A opção `--confirmar-email` confirma o e-mail, porque é você quem está operando o servidor:
   ```bash
   sudo docker compose run --rm ferramentas promover-admin seu-email@exemplo.com --confirmar-email
   ```
3. Entre no site, abra **Minha conta**, depois **Two-factor authentication**, e ative o aplicativo autenticador (Google Authenticator, Microsoft Authenticator, 1Password…). Sem 2FA o painel `/admin` fica bloqueado.

## 5. Backup

```bash
sudo mkdir -p -m 700 /backup/velas
sudo /opt/velas/deploy/producao/backup.sh          # primeiro backup (cria o repositório)
sudo /opt/velas/deploy/producao/restaurar-teste.sh # confere que dá para restaurar
```

Agende com `sudo crontab -e`:

```
# Backup todo dia às 3h30; teste de restauração no dia 1 de cada mês às 5h.
30 3 * * * /opt/velas/deploy/producao/backup.sh >> /var/log/velas-backup.log 2>&1
0 5 1 * *  /opt/velas/deploy/producao/restaurar-teste.sh >> /var/log/velas-backup.log 2>&1
```

O que entra no backup:

- o banco inteiro (`pg_dump`);
- as fotos originais e os metadados. As versões em vários tamanhos não entram, porque são regeradas a partir dos originais.

Tudo vai criptografado com restic. Ficam guardados 7 backups diários, 4 semanais e 6 mensais. Cada execução também confere uma parte dos dados.

> **Limite atual:** o backup fica na própria VPS. Ele protege contra apagar algo por engano ou um deploy errado, mas **não** contra perder a VPS inteira. Para mandar para fora (Backblaze B2, S3, outro servidor por SFTP), basta definir `RESTIC_REPOSITORY` e `BACKUP_REDE=bridge` no `.env`. Veja a [documentação do restic](https://restic.readthedocs.io/en/stable/030_preparing_a_new_repo.html).

**Restaurar de verdade** (por exemplo, numa VPS nova): suba o banco vazio com `docker compose up -d postgres`. Depois rode `restic restore` e `pg_restore` a partir do mesmo repositório, como faz o `restaurar-teste.sh`, e por fim `docker compose run --rm imagens regerar-versoes`.

## 6. Atualizar a loja

```bash
cd /opt/velas && sudo git pull
cd deploy/producao
sudo docker compose build
sudo docker compose run --rm ferramentas migrar
sudo docker compose up -d
```

## 7. Quando tiver domínio

1. No registro do domínio (Registro.br, por exemplo), crie registros **A** apontando para o IP da VPS: `minhaloja.com.br`, `www.minhaloja.com.br` e `img.minhaloja.com.br`.
2. No `.env`:
   ```
   ENDERECO_LOJA=minhaloja.com.br, www.minhaloja.com.br
   HOSTS_PERMITIDOS=minhaloja.com.br;www.minhaloja.com.br
   ENDERECO_FOTOS=img.minhaloja.com.br
   ENDERECO_PUBLICO_FOTOS=https://img.minhaloja.com.br
   ```
3. Rode `sudo docker compose up -d`. As fotos já salvas continuam funcionando, porque o banco guarda só o `id` delas e não o endereço.

## 8. Problemas comuns

| Sintoma | O que ver |
|---|---|
| Navegador avisa que o certificado é inválido | `sudo docker compose logs caddy`: as portas 80 e 443 precisam estar abertas na VPS **e** no firewall da Locaweb |
| `Healthy` não aparece | `sudo docker compose logs loja` (a loja recusa iniciar se faltar alguma configuração, e a mensagem diz qual) |
| Envio de fotos falha | `sudo docker compose logs imagens loja`; `IMAGENS_SEGREDO` precisa ser o mesmo para os dois |
| Disco enchendo | Página **Fotos** do painel (uso do disco e fotos órfãs) e `df -h` |
