using ELearning.Domain.Entities;
using ELearning.Domain.Enums;
using ELearning.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ELearning.Infrastructure.Data;

public static class UserDataSeeder
{
    private const long StartingStudentCode = 325704650;
    private const int TotalStudentsToSeed = 100;
    private const int StudentsPerSection = 25;
    private const int BatchNumber = 70;

    private static readonly (string FullName, string Gender)[] StudentProfiles =
    [
        ("Arafat Hossain", "Male"), ("Nusrat Jahan", "Female"), ("Mahmudul Hasan", "Male"), ("Tasnim Tabassum", "Female"),
        ("Sadia Afrin", "Female"), ("Rakibul Islam", "Male"), ("Farhan Sadik", "Male"), ("Meher Afroz Chowdhury", "Female"),
        ("Tanvir Rahman", "Male"), ("Samira Rahman", "Female"), ("Nayeem Ahmed", "Male"), ("Lamia Akter", "Female"),
        ("Shafiqul Islam", "Male"), ("Fariha Sultana", "Female"), ("Rashedul Karim", "Male"), ("humayra Kabir", "Female"),
        ("Tariqul Alam", "Male"), ("Zarin Tasnim", "Female"), ("Ashraful Haque", "Male"), ("Maliha Hossain", "Female"),
        ("Sajidul Islam", "Male"), ("Nafisa Anjum", "Female"), ("Imran Khan", "Male"), ("Tanjina Akter", "Female"),
        ("Kamrul Hasan", "Male"), ("Sumaiya Islam", "Female"), ("Mehedi Hasan", "Male"), ("Raisa Rahman", "Female"),
        ("Fahim Shahriar", "Male"), ("Anika Tabassum", "Female"), ("Sabbir Ahmed", "Male"), ("Jannatul Ferdous", "Female"),
        ("Nabil Hossain", "Male"), ("Sharmin Akter", "Female"), ("Hasibul Hasan", "Male"), ("Tania Sultana", "Female"),
        ("Mushfiqur Rahman", "Male"), ("Sabrina Yasmin", "Female"), ("Iftekhar Mahmud", "Male"), ("Nadia Parvin", "Female"),
        ("Rezaul Karim", "Male"), ("Farzana Yasmin", "Female"), ("Shihab Uddin", "Male"), ("Taslima Khatun", "Female"),
        ("Ariful Islam", "Male"), ("Rubaiya Rahman", "Female"), ("Zahidul Islam", "Male"), ("Mehnaz Chowdhury", "Female"),
        ("Sohel Rana", "Male"), ("Ishrat Jahan", "Female"), ("Sakib Al Hasan", "Male"), ("Mim Akter", "Female"),
        ("Monirul Islam", "Male"), ("Sanzida Afrin", "Female"), ("Touhidul Islam", "Male"), ("Fatema Tuz Zohora", "Female"),
        ("Rifat Ahmed", "Male"), ("Noshin Nawar", "Female"), ("Asif Iqbal", "Male"), ("bushra Rahman", "Female"),
        ("Kazi Arman", "Male"), ("Priyanka Das", "Female"), ("Soumik Saha", "Male"), ("Ananya Roy", "Female"),
        ("Dipankar Barua", "Male"), ("Puja Chakraborty", "Female"), ("Joydeb Sen", "Male"), ("Tithi Paul", "Female"),
        ("Alamin Hossain", "Male"), ("Roksana Begum", "Female"), ("Jubayer Ahmed", "Male"), ("Mitu Akter", "Female"),
        ("Habibur Rahman", "Male"), ("Shanta Islam", "Female"), ("Masud Rana", "Male"), ("Nasrin Sultana", "Female"),
        ("Emon Hossain", "Male"), ("Keya Moni", "Female"), ("Saimon Islam", "Male"), ("Dipa Chowdhury", "Female"),
        ("Raihan Kabir", "Male"), ("Sadia Zaman", "Female"), ("Naimur Rahman", "Male"), ("Afia Ibnat", "Female"),
        ("Redwan Ahmed", "Male"), ("Marjia Akter", "Female"), ("Salman Farsi", "Male"), ("Nowshin Tabassum", "Female"),
        ("Adnan Sami", "Male"), ("Umme Habiba", "Female"), ("Foysal Ahmed", "Male"), ("Khadija Tul Kubra", "Female"),
        ("Shakil Ahmed", "Male"), ("Tamanna Akter", "Female"), ("Rohan Mahmud", "Male"), ("Syeda Fabiha", "Female"),
        ("Yasin Arafat", "Male"), ("Munira Islam", "Female"), ("Zayed Khan", "Male"), ("Laboni Akter", "Female")
    ];

    private static readonly string[] DhakaAddresses =
    [
        "Mirpur-10, Dhaka-1216", "Dhanmondi Road 27, Dhaka-1209", "Uttara Sector-7, Dhaka-1230",
        "Mohammadpur, Dhaka-1207", "Banani Block-C, Dhaka-1213", "Bashundhara R/A, Dhaka-1229",
        "Badda Link Road, Dhaka-1212", "Panthapath, Dhaka-1205", "Motijheel, Dhaka-1000", "Khilgaon, Dhaka-1219"
    ];

    private static readonly string[] EducationBoards =
    [
        "HSC (Science) - Dhaka Board", "HSC (Science) - Rajshahi Board",
        "HSC (Science) - Chattogram Board", "HSC (Science) - Cumilla Board",
        "HSC (Science) - Sylhet Board"
    ];

    public static async Task SeedAsync(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        await SeedTeachersAsync(dbContext, userManager, logger, cancellationToken);
        await SeedStudentsAsync(dbContext, userManager, logger, cancellationToken);
    }

    private static async Task SeedTeachersAsync(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await dbContext.Teachers.AnyAsync(cancellationToken))
        {
            return;
        }

        var teachers = new[]
        {
            new
            {
                FullName = "Ayesha Rahman",
                Email = "ayesha.rahman@wub.edu.bd",
                Phone = "01711000001",
                Department = "Computer Science",
                Designation = "Senior Lecturer",
                ImagePath = "/uploads/teachers/03834db5a945433b823e8113a874db3a.jpg",
                Degree = "M.Sc. in Computer Science & Engineering",
                Institution = "Bangladesh University of Engineering and Technology (BUET)",
                Year = 2019
            },
            new
            {
                FullName = "Marcus Chen",
                Email = "marcus.chen@wub.edu.bd",
                Phone = "01711000002",
                Department = "Software Engineering",
                Designation = "Assistant Professor",
                ImagePath = "/uploads/teachers/8470ae5611c34623837dc472a59ab148.png",
                Degree = "M.Sc. in Software Engineering",
                Institution = "University of Dhaka",
                Year = 2018
            },
            new
            {
                FullName = "Nadia Williams",
                Email = "nadia.williams@wub.edu.bd",
                Phone = "01711000003",
                Department = "Data Science",
                Designation = "Lecturer",
                ImagePath = "/uploads/teachers/a649051aef6c45f7924e94ba6b7c0e6b.png",
                Degree = "M.Sc. in Applied Mathematics & Data Science",
                Institution = "Jahangirnagar University",
                Year = 2021
            },
            new
            {
                FullName = "Tanvir Ahmed",
                Email = "tanvir.ahmed@wub.edu.bd",
                Phone = "01711000004",
                Department = "Computer Science",
                Designation = "Associate Professor",
                ImagePath = "/uploads/teachers/03834db5a945433b823e8113a874db3a.jpg",
                Degree = "Ph.D. in Digital Systems & VLSI",
                Institution = "BUET",
                Year = 2016
            },
            new
            {
                FullName = "Farhana Islam",
                Email = "farhana.islam@wub.edu.bd",
                Phone = "01711000005",
                Department = "Information Technology",
                Designation = "Lecturer",
                ImagePath = "/uploads/teachers/a649051aef6c45f7924e94ba6b7c0e6b.png",
                Degree = "M.Sc. in Information Technology",
                Institution = "Islamic University of Technology (IUT)",
                Year = 2022
            }
        };

        var seededCount = 0;
        foreach (var item in teachers)
        {
            var appUser = await userManager.FindByEmailAsync(item.Email);
            if (appUser is null)
            {
                appUser = new ApplicationUser
                {
                    FullName = item.FullName,
                    Email = item.Email,
                    UserName = item.Email,
                    PhoneNumber = item.Phone,
                    Department = item.Department,
                    EmailConfirmed = true,
                    Role = UserRole.Teacher,
                    Status = UserStatus.Active,
                    CreatedAtUtc = DateTime.UtcNow
                };

                var createResult = await userManager.CreateAsync(appUser, "Teacher@123");
                if (!createResult.Succeeded)
                {
                    var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed teacher '{item.Email}': {errors}");
                }

                await userManager.AddToRoleAsync(appUser, UserRole.Teacher.ToString());
            }

            var teacher = new Teacher
            {
                UserId = appUser.Id,
                FullName = item.FullName,
                Email = item.Email,
                PhoneNumber = item.Phone,
                Department = item.Department,
                Designation = item.Designation,
                ImagePath = item.ImagePath,
                CreatedAtUtc = appUser.CreatedAtUtc,
                Qualifications =
                [
                    new TeacherQualification
                    {
                        DegreeName = item.Degree,
                        InstitutionName = item.Institution,
                        PassingYear = item.Year
                    },
                    new TeacherQualification
                    {
                        DegreeName = "B.Sc. in Computer Science & Engineering",
                        InstitutionName = "World University of Bangladesh",
                        PassingYear = item.Year - 3
                    }
                ]
            };

            await dbContext.Teachers.AddAsync(teacher, cancellationToken);
            seededCount++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} Teacher records.", seededCount);
    }

    private static async Task SeedStudentsAsync(
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await dbContext.Students.AnyAsync(cancellationToken))
        {
            return;
        }

        var bangladeshId = await dbContext.Countries
            .Where(c => c.Code == "BD" || c.Name == "Bangladesh")
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        for (var i = 0; i < TotalStudentsToSeed; i++)
        {
            var code = (StartingStudentCode + i).ToString("D10");
            var sectionIndex = i / StudentsPerSection;
            var section = ((char)('A' + sectionIndex)).ToString();
            var (rawName, gender) = StudentProfiles[i];
            var fullName = char.ToUpper(rawName[0]) + rawName[1..];
            var email = $"{code}@student.wub.edu.bd";
            var phone = $"017{12000000 + i:D8}";
            var department = "Computer Science & Engineering";

            var appUser = await userManager.FindByEmailAsync(email);
            if (appUser is null)
            {
                appUser = new ApplicationUser
                {
                    FullName = fullName,
                    Email = email,
                    UserName = email,
                    PhoneNumber = phone,
                    StudentId = code,
                    Department = department,
                    EmailConfirmed = true,
                    Role = UserRole.Student,
                    Status = UserStatus.Active,
                    CreatedAtUtc = DateTime.UtcNow
                };

                var createResult = await userManager.CreateAsync(appUser, code);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed student '{email}': {errors}");
                }

                await userManager.AddToRoleAsync(appUser, UserRole.Student.ToString());
            }

            var masterSectionId = sectionIndex + 1;
            var dob = new DateOnly(2002 + (i % 4), (i % 12) + 1, ((i * 3) % 28) + 1);

            await dbContext.Students.AddAsync(new Student
            {
                UserId = appUser.Id,
                StudentId = code,
                FullName = fullName,
                Email = email,
                PhoneNumber = phone,
                Batch = BatchNumber.ToString(),
                MasterBatchId = 1,
                Section = section,
                MasterSectionId = masterSectionId,
                Department = department,
                DepartmentId = 1,
                ImagePath = "/uploads/students/6f67de47743a49febc35378d6f283902.png",
                Address = DhakaAddresses[i % DhakaAddresses.Length],
                Nationality = "Bangladeshi",
                Country = "Bangladesh",
                CountryId = bangladeshId,
                DateOfBirth = dob,
                Gender = gender,
                EducationalBackground = EducationBoards[i % EducationBoards.Length],
                CreatedAtUtc = appUser.CreatedAtUtc
            }, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} valid Student records with profiles for Batch {Batch}.", TotalStudentsToSeed, BatchNumber);
    }
}
