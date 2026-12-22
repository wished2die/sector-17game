# Include inside the existing certificate-backed, game-IP HTTPS server block only.
location ^~ /sector17-api/v1/ {
    access_log off;
    client_max_body_size 4k;
    proxy_http_version 1.1;
    proxy_set_header Host $host;
    proxy_set_header X-Real-IP $remote_addr;
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection "upgrade";
    proxy_set_header Authorization $http_authorization;
    proxy_buffering off;
    proxy_read_timeout 75s;
    proxy_send_timeout 30s;
    proxy_pass http://127.0.0.1:28741;
}
