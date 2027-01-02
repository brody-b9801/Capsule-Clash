package main
 
import (
	"encoding/json"
    "context"
	"math/big"
	"crypto/rand"  
	"log"
	"strconv"
	"time"
	"github.com/aws/aws-sdk-go-v2/aws"
	"github.com/aws/aws-sdk-go-v2/config"
	"github.com/aws/aws-sdk-go-v2/service/dynamodb/types"
    "github.com/aws/aws-lambda-go/lambda"
	"github.com/aws/aws-lambda-go/events"
	"github.com/aws/aws-sdk-go-v2/service/dynamodb"
)

var db *dynamodb.Client

const readableChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
const codeLength = 5
 
type RequestStructure struct {
	SteamTicket string
	IsPrivate bool
}

func HandleRequest(ctx context.Context, req events.APIGatewayV2HTTPRequest) (events.APIGatewayV2HTTPResponse, error) {
    if (req.RequestContext.HTTP.Method == "POST") {
		var body RequestStructure
		err := json.Unmarshal([]byte(req.Body), &body)
		if (err != nil) {
			return CreateResponse(400, "", "Unable to parse JSON")
		} else if (!IsValidTicket(body.SteamTicket)) {
			return CreateResponse(400, "", "Invalid Steam Auth Ticket")
		}
		id, err := GenerateRoomId(codeLength)
		if (err != nil) {
			return CreateResponse(500, "", "Failed to generate room code")
		}
		_, err = db.PutItem(ctx, &dynamodb.PutItemInput{
			TableName: aws.String("RoomList"),
			Item: map[string]types.AttributeValue{
					"roomKey":   &types.AttributeValueMemberS{Value: id},
					"isPrivate": &types.AttributeValueMemberBOOL{Value: body.IsPrivate},
					"expiresAt": &types.AttributeValueMemberN{Value:strconv.FormatInt(time.Now().Add(24*time.Hour).Unix(), 10)},
			},
			ConditionExpression: aws.String("attribute_not_exists(roomKey)"),
		})

		if (err != nil) {
			log.Printf("PutItem failed: %v", err)
			return CreateResponse(500, "", "Failed to write to DynamoDB")
		}
 		return CreateResponse(202, id, "Success")
	}
	return CreateResponse(405, "", "Method not allowed")
}

func IsValidTicket(ticket string) bool {
	if (ticket == "") {
		return false
	}
	return true
}

func CreateResponse(status int, id string, message string) (events.APIGatewayV2HTTPResponse, error){
	data, _ := json.Marshal(map[string]string{"roomID":id,"message":message})
	return events.APIGatewayV2HTTPResponse{
			StatusCode: status,
			Headers:    map[string]string{"Content-Type": "application/json"},
			Body:       string(data),
	}, nil
}
 
func GenerateRoomId(length int) (string, error) {
	res := make([]byte, length)
	for i := 0; i < length; i++ {
		index, err := rand.Int(rand.Reader, big.NewInt(int64(len(readableChars))))
		if (err != nil) {
			return "", err
		}
		res[i] = readableChars[index.Int64()]
	}
	return string(res), nil
}

func main() {
	cfg, err := config.LoadDefaultConfig(context.Background())
	if (err != nil) {
		log.Fatalf("Failed to load AWS config: %v", err)
	}
	db = dynamodb.NewFromConfig(cfg)
    lambda.Start(HandleRequest)
}