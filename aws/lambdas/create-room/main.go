package main
 
import (
	"encoding/json"
    "context"
    "github.com/aws/aws-lambda-go/lambda"
	"github.com/aws/aws-lambda-go/events"
)
 
type RequestStructure struct {
	SteamTicket string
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
		id := GenerateRoomId()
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
 
func GenerateRoomId() string {
	return "temp"
}

func main() {
    lambda.Start(HandleRequest)
}