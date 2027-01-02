#!/usr/bin/env bash
set -euo pipefail
echo "Running deploy.sh..."
cd "$(dirname "$0")/.."

deploy_lambda() {
    echo "Deploying Lambda..."
    cd lambdas/create-room
    GOOS=linux GOARCH=amd64 CGO_ENABLED=0 go build -tags lambda.norpc -o bootstrap .
    go run github.com/aws/aws-lambda-go/cmd/build-lambda-zip@latest -o function.zip bootstrap
    aws lambda update-function-code --function-name create-room --zip-file fileb://function.zip --query LastUpdateStatus
    aws lambda wait function-updated --function-name create-room
    echo "Deployed create-room"
}

deploy_terraform() {
    echo "Terraform deploy not implemented yet"
}

case "${1:-}" in
    lambda)    deploy_lambda ;;
    terraform) deploy_terraform ;;
    all)       deploy_terraform; deploy_lambda ;;
    *)
    echo "Usage: deploy.sh lambda|terraform|all"; exit 1 ;;
esac